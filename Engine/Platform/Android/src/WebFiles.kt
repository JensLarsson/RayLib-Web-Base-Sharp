package engine.app

import android.content.res.AssetManager
import android.webkit.WebResourceResponse
import androidx.webkit.WebViewAssetLoader
import java.io.IOException

/**
 * Serves the game's web build to the web view, from the app's assets, where Gradle packs it under web/. Each file goes
 * with the type a browser needs to take it: WebAssembly and JavaScript modules are refused under any other.
 */
internal class WebFiles(private val assets: AssetManager) : WebViewAssetLoader.PathHandler {
    override fun handle(path: String): WebResourceResponse {
        val file = if (path.isEmpty() || path.endsWith("/")) path + "index.html" else path
        return try {
            val type = typeOf(file)
            val text = type.startsWith("text/") || type == "application/json"
            WebResourceResponse(type, if (text) "utf-8" else null, assets.open("web/$file"))
        } catch (e: IOException) {
            WebResourceResponse("text/plain", "utf-8", 404, "Not Found", emptyMap(), null)
        }
    }

    private fun typeOf(file: String) = when (file.substringAfterLast('.', "").lowercase()) {
        "html" -> "text/html"
        "js", "mjs" -> "text/javascript"
        "wasm" -> "application/wasm"
        "json", "map" -> "application/json"
        "css" -> "text/css"
        "txt" -> "text/plain"
        "png" -> "image/png"
        "jpg", "jpeg" -> "image/jpeg"
        "webp" -> "image/webp"
        "svg" -> "image/svg+xml"
        "ico" -> "image/x-icon"
        "ttf" -> "font/ttf"
        "woff2" -> "font/woff2"
        "ogg" -> "audio/ogg"
        "mp3" -> "audio/mpeg"
        "wav" -> "audio/wav"
        else -> "application/octet-stream"
    }
}
