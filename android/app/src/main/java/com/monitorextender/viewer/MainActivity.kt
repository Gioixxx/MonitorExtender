package com.monitorextender.viewer

import android.content.ActivityNotFoundException
import android.content.Context
import android.content.Intent
import android.net.Uri
import android.os.Bundle
import android.text.method.LinkMovementMethod
import android.view.View
import android.widget.Button
import android.widget.TextView
import android.widget.Toast
import androidx.activity.ComponentActivity
import androidx.core.content.edit
import androidx.core.text.HtmlCompat
import androidx.lifecycle.lifecycleScope
import com.monitorextender.viewer.databinding.ActivityMainBinding
import com.monitorextender.viewer.databinding.HomeConnectionsBinding
import kotlinx.coroutines.async
import kotlinx.coroutines.launch

/**
 * Schermata di partenza: le due strade per collegarsi, ciascuna con il proprio stato.
 *
 * Le vie sono mostrate separate e non nascoste dietro un solo pulsante "cerca" che prova il
 * cavo e ripiega sulla rete in silenzio: chi usa l'app non avrebbe modo di sapere che il cavo
 * esiste, ne' perche' non ha funzionato. Quando il cavo non e' disponibile, la scheda dice
 * esattamente quale comando eseguire sul PC.
 */
class MainActivity : ComponentActivity() {

    private lateinit var binding: ActivityMainBinding

    private val links: HomeConnectionsBinding get() = binding.connections

    private val prefs by lazy { getSharedPreferences(PREFS, Context.MODE_PRIVATE) }

    private var usbServer: Discovery.Server? = null
    private var lanServer: Discovery.Server? = null

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        binding = ActivityMainBinding.inflate(layoutInflater)
        setContentView(binding.root)

        limitContentWidth()
        // Ruotando il tablet l'activity viene ricreata: il pannello aperto deve restare aperto.
        if (savedInstanceState?.getBoolean(KEY_MANUAL_OPEN) == true) {
            links.manual.visibility = View.VISIBLE
        }
        links.address.setText(prefs.getString(KEY_ADDRESS, ""))

        val connectUsb = View.OnClickListener {
            usbServer?.let { connect(it.hostAndPort, ViewerActivity::class.java) }
        }
        val connectLan = View.OnClickListener {
            lanServer?.let { connect(it.hostAndPort, ViewerActivity::class.java) }
        }
        links.usbCard.setOnClickListener(connectUsb)
        links.usbConnect.setOnClickListener(connectUsb)
        links.wifiCard.setOnClickListener(connectLan)
        links.wifiConnect.setOnClickListener(connectLan)
        links.recheck.setOnClickListener { probe() }
        links.writeAddress.setOnClickListener { toggleManual() }

        links.connectNative.setOnClickListener { connectManual(ViewerActivity::class.java) }
        links.connectWebView.setOnClickListener { connectManual(WebViewerActivity::class.java) }

        binding.footer.portfolio.setOnClickListener { openLink(R.string.portfolio_url) }
        binding.footer.github.setOnClickListener { openLink(R.string.github_url) }

        // fromHtml serve solo per il link "Scaricalo da GitHub" dentro la frase: il testo
        // grezzo della stringa contiene un tag <a>, altrimenti comparirebbe letteralmente.
        links.pcSetupHint.text =
            HtmlCompat.fromHtml(getString(R.string.pc_setup_hint), HtmlCompat.FROM_HTML_MODE_LEGACY)
        links.pcSetupHint.movementMethod = LinkMovementMethod.getInstance()
    }

    private fun toggleManual() {
        val show = links.manual.visibility != View.VISIBLE
        links.manual.visibility = if (show) View.VISIBLE else View.GONE
        if (show) links.address.requestFocus()
    }

    private fun openLink(urlRes: Int) {
        val url = getString(urlRes)
        try {
            startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(url)))
        } catch (_: ActivityNotFoundException) {
            // Tablet senza browser: si mostra l'indirizzo, cosi' si puo' aprire altrove.
            Toast.makeText(this, url, Toast.LENGTH_LONG).show()
        }
    }

    override fun onSaveInstanceState(outState: Bundle) {
        super.onSaveInstanceState(outState)
        outState.putBoolean(KEY_MANUAL_OPEN, links.manual.visibility == View.VISIBLE)
    }

    override fun onResume() {
        super.onResume()
        // Tornando indietro dal viewer lo stato puo' essere cambiato: il cavo puo' essere
        // stato collegato nel frattempo, o il server riavviato.
        probe()
    }

    /**
     * Su un tablet in orizzontale lo schermo e' largo oltre mille dp: senza un limite le righe
     * degli ingressi si stirerebbero da un bordo all'altro e diventerebbero illeggibili.
     */
    private fun limitContentWidth() {
        val maxWidth = resources.getDimensionPixelSize(R.dimen.home_max_width)
        binding.content.post {
            val available = (binding.content.parent as View).width
            if (available > maxWidth) {
                binding.content.layoutParams = binding.content.layoutParams.apply {
                    width = maxWidth
                }
            }
        }
    }

    private fun probe() {
        setChecking()
        lifecycleScope.launch {
            // Le due ricerche partono insieme: quella sulla rete impiega fino a due secondi
            // e non deve far aspettare la risposta del cavo, che e' immediata.
            val usb = async { Discovery.findUsb() }
            val lan = async { Discovery.findOnLan() }

            usbServer = usb.await()
            lanServer = lan.await()

            showUsb(usbServer)
            showLan(lanServer)
        }
    }

    private fun setChecking() {
        links.recheck.isEnabled = false
        links.usbState.text = getString(R.string.checking)
        links.wifiState.text = getString(R.string.checking)
        links.usbStatus.text = ""
        links.wifiStatus.text = ""
        links.usbCommand.visibility = View.GONE
        setUsbCard(false)
        setWifiCard(false)
    }

    private fun showUsb(server: Discovery.Server?) {
        links.recheck.isEnabled = true
        if (server != null) {
            links.usbState.text = getString(R.string.usb_ready)
            links.usbStatus.text = getString(R.string.usb_ready_detail, server.name)
            links.usbCommand.visibility = View.GONE
        } else {
            links.usbState.text = getString(R.string.usb_missing)
            links.usbStatus.text = getString(R.string.usb_missing_detail)
            // Il comando compare solo quando serve davvero: e' l'unica cosa da fare per attivare
            // il cavo, e tenerlo sempre visibile lo trasformerebbe in rumore.
            links.usbCommand.visibility = View.VISIBLE
        }
        setUsbCard(server != null)
    }

    private fun showLan(server: Discovery.Server?) {
        if (server != null) {
            links.wifiState.text = getString(R.string.wifi_ready)
            links.wifiStatus.text =
                getString(R.string.wifi_ready_detail, server.name, server.hostAndPort)
        } else {
            links.wifiState.text = getString(R.string.wifi_missing)
            links.wifiStatus.text = getString(R.string.wifi_missing_detail)
        }
        setWifiCard(server != null)
    }

    private fun setUsbCard(available: Boolean) = setCardState(
        links.usbCard, links.usbTitle, links.usbState, links.usbStatus, links.usbConnect, available
    )

    private fun setWifiCard(available: Boolean) = setCardState(
        links.wifiCard, links.wifiTitle, links.wifiState, links.wifiStatus, links.wifiConnect, available
    )

    /**
     * Un ingresso disponibile diventa un riquadro bianco con il suo pulsante; uno non
     * disponibile resta solo contornato ma leggibile, perche' e' proprio li' che si trova
     * la spiegazione di cosa fare. Lo stato e' scritto, non affidato al solo colore.
     */
    private fun setCardState(
        card: View,
        title: TextView,
        state: TextView,
        detail: TextView,
        connect: Button,
        available: Boolean,
    ) {
        card.isEnabled = available
        card.isClickable = available
        // Il pulsante dentro la scheda e' il bersaglio per tastiera e lettore di schermo.
        card.isFocusable = false
        card.setBackgroundResource(
            if (available) R.drawable.card_ready else R.drawable.card_idle
        )
        title.setTextColor(getColor(if (available) R.color.navy else R.color.ink))
        detail.setTextColor(getColor(if (available) R.color.navy else R.color.ink_dim))
        state.setTextColor(getColor(if (available) R.color.navy else R.color.ink_dim))
        if (available) state.setBackgroundResource(R.drawable.pill_ready) else state.background = null
        connect.visibility = if (available) View.VISIBLE else View.GONE
    }

    private fun connectManual(target: Class<*>) {
        val address = ServerAddress.normalize(links.address.text.toString())
        if (address == null) {
            links.address.error = getString(R.string.address_invalid)
            return
        }
        connect(address, target)
    }

    private fun connect(hostAndPort: String, target: Class<*>) {
        prefs.edit { putString(KEY_ADDRESS, hostAndPort) }
        val url = if (target == WebViewerActivity::class.java) {
            ServerAddress.pageUrl(hostAndPort)
        } else {
            ServerAddress.streamUrl(hostAndPort)
        }
        startActivity(Intent(this, target).putExtra(EXTRA_URL, url))
    }

    companion object {
        const val EXTRA_URL = "url"
        private const val PREFS = "monitorextender"
        private const val KEY_ADDRESS = "address"
        private const val KEY_MANUAL_OPEN = "manual_open"
    }
}
