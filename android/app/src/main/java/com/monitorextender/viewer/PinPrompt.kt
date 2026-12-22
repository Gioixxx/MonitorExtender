package com.monitorextender.viewer

import android.app.Activity
import android.app.AlertDialog
import android.content.Context
import android.text.InputType
import android.widget.EditText
import androidx.core.content.edit
import okhttp3.Credentials

/** Il PIN del PC, chiesto una volta e ricordato. Serve solo via rete: dal cavo il server non lo vuole. */
object PinStore {

    private const val PREFS = "monitorextender"
    private const val KEY_PIN = "pin"

    fun load(context: Context): String? =
        context.getSharedPreferences(PREFS, Context.MODE_PRIVATE).getString(KEY_PIN, null)

    fun save(context: Context, pin: String) =
        context.getSharedPreferences(PREFS, Context.MODE_PRIVATE).edit { putString(KEY_PIN, pin) }

    /** Valore dell'intestazione Authorization; il nome utente al server non interessa. */
    fun authorization(pin: String): String = Credentials.basic(USER, pin)

    const val USER = "pin"
}

object PinPrompt {

    /** Il PIN scritto viene salvato prima di richiamare [onPin]. */
    fun show(activity: Activity, onPin: (String) -> Unit, onCancel: () -> Unit): AlertDialog {
        val field = EditText(activity).apply {
            inputType = InputType.TYPE_CLASS_NUMBER
            hint = activity.getString(R.string.pin_hint)
        }

        return AlertDialog.Builder(activity)
            .setTitle(R.string.pin_title)
            .setMessage(
                if (PinStore.load(activity) == null) R.string.pin_message else R.string.pin_wrong
            )
            .setView(field)
            .setPositiveButton(R.string.connect_native) { _, _ ->
                val pin = field.text.toString().trim()
                PinStore.save(activity, pin)
                onPin(pin)
            }
            .setNegativeButton(android.R.string.cancel) { _, _ -> onCancel() }
            .setOnCancelListener { onCancel() }
            .show()
    }
}
