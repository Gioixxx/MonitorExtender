package com.monitorextender.viewer

import android.os.Bundle
import android.view.View
import android.view.WindowManager
import androidx.activity.ComponentActivity
import androidx.core.view.WindowCompat
import androidx.core.view.WindowInsetsCompat
import androidx.core.view.WindowInsetsControllerCompat
import androidx.lifecycle.lifecycleScope
import com.monitorextender.viewer.databinding.ActivityViewerBinding
import okhttp3.HttpUrl.Companion.toHttpUrlOrNull
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.channels.BufferOverflow
import kotlinx.coroutines.channels.Channel
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.delay
import kotlinx.coroutines.ensureActive
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import kotlinx.coroutines.suspendCancellableCoroutine
import kotlinx.coroutines.withContext
import okhttp3.Call
import okhttp3.OkHttpClient
import okhttp3.Request
import java.util.concurrent.TimeUnit
import kotlin.coroutines.resume

/** Viewer nativo: legge lo stream MJPEG e lo disegna su una SurfaceView. */
class ViewerActivity : ComponentActivity() {

    private lateinit var binding: ActivityViewerBinding
    private lateinit var url: String
    private var streaming: Job? = null
    private var overlayVisible = false
    private var autoRevealed = false
    private var controllingPc = false
    private var input: InputSender? = null

    /** La richiesta dello stream in corso: annullare la coroutine da solo non chiude il socket. */
    @Volatile
    private var activeCall: Call? = null

    private val client = OkHttpClient.Builder()
        .connectTimeout(5, TimeUnit.SECONDS)
        // Lo stream non finisce mai: un timeout complessivo lo troncherebbe a meta'.
        // Conta solo la pausa massima tra due frame.
        .callTimeout(0, TimeUnit.SECONDS)
        .readTimeout(10, TimeUnit.SECONDS)
        .retryOnConnectionFailure(false)
        .build()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        binding = ActivityViewerBinding.inflate(layoutInflater)
        setContentView(binding.root)

        val extra = intent.getStringExtra(MainActivity.EXTRA_URL)
        if (extra == null) {
            finish()
            return
        }
        url = extra

        // Guardare un monitor senza toccare lo schermo lo farebbe spegnere dopo un minuto.
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        goImmersive()

        setUpTouch()
    }

    /**
     * Il controllo del PC si attiva solo via cavo: il server accetta i comandi di mouse
     * unicamente da loopback, quindi sulla WiFi non varrebbe nemmeno la pena mandarli. Li' il
     * tocco resta quello che era, cioe' mostra e nasconde le statistiche.
     */
    private fun setUpTouch() {
        val base = url.substringBefore("/stream")
        val host = base.toHttpUrlOrNull()?.host

        if (host != null && (host == "127.0.0.1" || host == "localhost")) {
            val sender = InputSender(base, lifecycleScope).also { input = it }
            binding.video.setOnTouchListener(TouchController(sender) { toggleOverlay() })
            controllingPc = true
        } else {
            binding.root.setOnClickListener { toggleOverlay() }
        }
    }

    /**
     * Con il controllo del PC attivo ogni tocco e' un click, quindi le statistiche si aprono
     * con tre dita — un gesto che nessuno indovina. Mostrarle qualche secondo all'apertura e'
     * l'unico modo di far sapere che esistono e come richiamarle.
     */
    private fun revealOverlayHint() {
        if (overlayVisible) return

        overlayVisible = true
        autoRevealed = true
        binding.stats.text = getString(
            if (controllingPc) R.string.overlay_hint_touch else R.string.overlay_hint_tap
        )
        binding.stats.visibility = View.VISIBLE

        binding.stats.postDelayed({
            // Se nel frattempo l'hai aperto tu, non te lo chiudo in faccia.
            if (autoRevealed) {
                autoRevealed = false
                overlayVisible = false
                binding.stats.visibility = View.GONE
            }
        }, HINT_MS)
    }

    override fun onStart() {
        super.onStart()
        streaming = lifecycleScope.launch(Dispatchers.IO) { streamWithRetry() }
    }

    override fun onStop() {
        super.onStop()
        // Fuori schermo non si consuma banda ne' batteria: il server smette di catturare
        // appena l'ultimo client si scollega.
        streaming?.cancel()
        streaming = null
        // Senza questo la connessione restava aperta e il PC continuava a catturare: la lettura
        // e' bloccante e non si accorge che la coroutine e' stata annullata.
        activeCall?.cancel()
        activeCall = null
    }

    override fun onDestroy() {
        input?.close()
        input = null
        super.onDestroy()
    }

    override fun onWindowFocusChanged(hasFocus: Boolean) {
        super.onWindowFocusChanged(hasFocus)
        // Le barre di sistema tornano da sole dopo uno swipe: qui si rimandano via.
        if (hasFocus) goImmersive()
    }

    private fun goImmersive() {
        WindowCompat.setDecorFitsSystemWindows(window, false)
        WindowInsetsControllerCompat(window, binding.root).apply {
            hide(WindowInsetsCompat.Type.systemBars())
            systemBarsBehavior = WindowInsetsControllerCompat.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE
        }
    }

    private fun toggleOverlay() {
        autoRevealed = false
        overlayVisible = !overlayVisible
        binding.stats.visibility = if (overlayVisible) View.VISIBLE else View.GONE
    }

    /**
     * Si riconnette da sola: il PC che va in standby, la WiFi che cade o il server riavviato
     * non devono costringere a rientrare nell'app.
     */
    private suspend fun streamWithRetry() = coroutineScope {
        val backoff = Backoff()
        while (isActive) {
            try {
                stream(backoff)
            } catch (e: CancellationException) {
                throw e // uscita normale da onStop
            } catch (_: PinRequiredException) {
                // Ritentare da soli con lo stesso PIN porterebbe solo al blocco del server.
                if (askPin()) continue
                withContext(Dispatchers.Main) { finish() }
                break
            } catch (_: LockedOutException) {
                showStatus(getString(R.string.pin_locked))
                delay(LOCKED_RETRY_MS)
                continue
            } catch (e: Exception) {
                showStatus(getString(R.string.stream_error, e.message ?: e.javaClass.simpleName))
            }
            if (!isActive) break

            val wait = backoff.nextDelayMs()
            showStatus(getString(R.string.reconnecting, wait / 1000.0))
            delay(wait)
        }
    }

    /** Falso se l'utente rinuncia. */
    private suspend fun askPin(): Boolean = withContext(Dispatchers.Main) {
        suspendCancellableCoroutine { continuation ->
            val dialog = PinPrompt.show(
                this@ViewerActivity,
                onPin = { continuation.resume(true) },
                onCancel = { continuation.resume(false) },
            )
            continuation.invokeOnCancellation { dialog.dismiss() }
        }
    }

    private fun streamRequest(): Request {
        val request = Request.Builder().url(url)
        // Dal cavo il PIN non serve, e non c'e' motivo di mandarlo.
        val overNetwork = input == null
        PinStore.load(this)?.takeIf { overNetwork }?.let {
            request.header("Authorization", PinStore.authorization(it))
        }
        return request.build()
    }

    /**
     * Leggere, decodificare e disegnare erano un ciclo solo, sullo stesso thread: per i 10-20 ms
     * spesi a decodificare e disegnare, il socket non veniva svuotato. I byte si accumulavano nel
     * buffer del kernel, e siccome MJPEG su TCP non scarta niente, quei frame arretrati venivano
     * comunque mostrati uno per uno — la latenza cresceva e non rientrava piu' nemmeno quando la
     * rete tornava veloce.
     *
     * Ora la lettura ha una coroutine sua e non si ferma mai; la coda tiene **un solo** frame e
     * chi arriva butta fuori chi c'era prima. Cosi' il ritardo non si accumula: quello che il
     * tablet non fa in tempo a disegnare viene scartato subito invece di essere mostrato tardi.
     */
    private suspend fun stream(backoff: Backoff) = coroutineScope {
        val call = client.newCall(streamRequest())
        activeCall = call
        // Se onStop e' passato prima dell'assegnazione non ha trovato niente da annullare.
        ensureActive()
        call.execute().use { response ->
            if (response.code == 401) throw PinRequiredException()
            if (response.code == 429) throw LockedOutException()
            if (!response.isSuccessful) throw java.io.IOException("HTTP ${response.code}")

            backoff.reset()
            showStatus(null)
            withContext(Dispatchers.Main) { revealOverlayHint() }

            val mjpeg = MjpegStream(checkNotNull(response.body).byteStream())

            // I buffer girano invece di essere allocati: chi decodifica restituisce il suo
            // quando ha finito, e anche il frame scartato dalla coda rende il proprio
            // (onUndeliveredElement), altrimenti il giro si svuoterebbe a ogni sorpasso.
            val free = Channel<ByteArray>(Channel.UNLIMITED)
            repeat(BUFFERS) { free.trySend(ByteArray(FRAME_BUFFER_BYTES)) }

            val frames = Channel<MjpegStream.Frame>(
                capacity = 1,
                onBufferOverflow = BufferOverflow.DROP_OLDEST,
            ) { dropped -> free.trySend(dropped.data) }

            val reader = launch(Dispatchers.IO) {
                try {
                    while (isActive) {
                        val buffer = free.tryReceive().getOrNull() ?: ByteArray(FRAME_BUFFER_BYTES)
                        frames.send(mjpeg.nextFrame(buffer))
                    }
                } finally {
                    frames.close()
                }
            }

            try {
                val decoder = JpegDecoder()
                val stats = StreamStats()

                for (frame in frames) {
                    val bitmap = decoder.decode(frame)
                    free.trySend(frame.data)
                    if (bitmap == null) continue

                    binding.video.drawFrame(bitmap)
                    // Il suggerimento resta finche' non scade: sovrascriverlo con i numeri lo
                    // renderebbe illeggibile prima ancora di essere stato letto.
                    if (stats.onFrame(frame.length) && overlayVisible && !autoRevealed) {
                        val text = stats.format()
                        withContext(Dispatchers.Main) { binding.stats.text = text }
                    }
                }

                // Il lettore si e' fermato: la sua eccezione e' il vero motivo della fine dello
                // stream, e deve arrivare a chi gestisce la riconnessione.
                reader.join()
            } finally {
                reader.cancel()
            }
        }
    }

    private suspend fun showStatus(message: String?) = withContext(Dispatchers.Main) {
        binding.status.text = message ?: ""
        binding.status.visibility = if (message == null) View.GONE else View.VISIBLE
    }

    private class PinRequiredException : java.io.IOException()

    private class LockedOutException : java.io.IOException()

    private companion object {
        const val HINT_MS = 5000L
        const val LOCKED_RETRY_MS = 60_000L

        /**
         * Tre bastano e servono tutti: uno in decodifica, uno in coda, uno in scrittura. Con due
         * il lettore tornerebbe a scrivere sul buffer che il decodificatore sta ancora leggendo.
         */
        const val BUFFERS = 3
        const val FRAME_BUFFER_BYTES = 256 * 1024
    }
}
