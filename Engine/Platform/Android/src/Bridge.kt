package engine.app

import android.net.Uri
import android.util.Log
import android.webkit.WebView
import androidx.webkit.JavaScriptReplyProxy
import androidx.webkit.WebMessageCompat
import androidx.webkit.WebViewCompat
import org.json.JSONException
import org.json.JSONObject

/**
 * The channel between the page and the app: app.js on the page's side, as window.engineApp, and this on the app's.
 * Every message, both ways, is JSON: { kind, id, data }. A request carries an id, and its answer goes back as
 * { kind: "answer", id, data }; a message without an id gets none. The web view lets only the game's own page reach
 * it (GameActivity), and this takes messages from its main frame alone.
 *
 * The engine's kinds are handled in [GameActivity]. A game adds its own with [handle], and sends from the page with
 * Engine.NativeApp.Post or Request. Everything here runs on the main thread.
 */
class Bridge : WebViewCompat.WebMessageListener {
    /** What the app does with a message of one kind; [answer] goes back to the page, for a request. */
    fun interface Handler {
        /**
         * [data] is the message's data, as org.json reads it: a JSONObject, JSONArray, String, Boolean, number, or
         * null. A handler may answer later, after something the player does, but must answer a request once.
         */
        fun handle(data: Any?, answer: Answer)
    }

    fun interface Answer {
        /** [data] goes to the page as JSON: a JSONObject, JSONArray, String, Boolean, number, Map, List, or null. */
        fun send(data: Any?)
    }

    private val handlers = HashMap<String, Handler>()
    private val waiting = HashMap<Int, (Any?) -> Unit>()
    private var page: JavaScriptReplyProxy? = null
    private var nextId = 1

    /** The page has said hello: messages reach it from now on. */
    val connected get() = page != null

    /** Handles messages of [kind] from the page with [handler], in place of any handler it had. */
    fun handle(kind: String, handler: Handler) {
        handlers[kind] = handler
    }

    /** Sends the page a message; until it has said hello, it is dropped. */
    fun send(kind: String, data: Any? = null) = post(kind, data, null)

    /** Asks the page; [answer] gets its answer. */
    fun request(kind: String, data: Any? = null, answer: (Any?) -> Unit) {
        val id = nextId++
        waiting[id] = answer
        post(kind, data, id)
    }

    /** The page is gone (its renderer stopped): nothing more goes to it. */
    fun disconnect() {
        page = null
        waiting.clear()
    }

    override fun onPostMessage(
        view: WebView,
        message: WebMessageCompat,
        sourceOrigin: Uri,
        isMainFrame: Boolean,
        replyProxy: JavaScriptReplyProxy,
    ) {
        if (!isMainFrame) return
        val m = try {
            JSONObject(message.data ?: return)
        } catch (e: JSONException) {
            Log.w(TAG, "A message from the page that isn't JSON", e)
            return
        }
        val kind = m.optString("kind")
        val id = if (m.isNull("id")) null else m.optInt("id")
        val data = m.opt("data").takeUnless { it == JSONObject.NULL }
        if (kind == "answer") {
            if (id != null) waiting.remove(id)?.invoke(data)
            return
        }
        if (kind == "hello") {
            // A new page, at the start or after a reload: messages go to it from now on.
            page = replyProxy
            waiting.clear()
        }
        val handler = handlers[kind]
        if (handler == null) {
            Log.w(TAG, "A message from the page of a kind the app doesn't handle: $kind")
            if (id != null) post("answer", null, id)
            return
        }
        handler.handle(data) { answer -> if (id != null) post("answer", answer, id) }
    }

    private fun post(kind: String, data: Any?, id: Int?) {
        val m = JSONObject().put("kind", kind).put("data", JSONObject.wrap(data) ?: JSONObject.NULL)
        if (id != null) m.put("id", id)
        page?.postMessage(m.toString())
    }
}
