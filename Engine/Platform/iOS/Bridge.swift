import WebKit

/// The channel between the page and the app: app.js on the page's side, as window.engineApp, and this on the app's.
/// Every message, both ways, is JSON: { kind, id, data }. A request carries an id, and its answer goes back as
/// { kind: "answer", id, data }; a message without an id gets none. Only the game's own page reaches it: its main
/// frame, from app://game.
///
/// The engine's kinds are handled in `GameViewController`. A game adds its own with `handle`, and sends from the page
/// with Engine.NativeApp.Post or Request. Everything here runs on the main thread.
@MainActor
final class Bridge: NSObject, WKScriptMessageHandler {
    /// Sends the page the answer to its request: a dictionary, array, String, Bool, number, or nil, as JSON takes them.
    typealias Answer = (Any?) -> Void

    /// What the app does with a message of one kind. `data` is the message's data, as JSONSerialization reads it. A
    /// handler may answer later, after something the player does, but must answer a request once.
    typealias Handler = (_ data: Any?, _ answer: @escaping Answer) -> Void

    weak var webView: WKWebView?
    private var handlers: [String: Handler] = [:]
    private var waiting: [Int: (Any?) -> Void] = [:]
    private var nextId = 1

    /// The page has said hello: messages reach it from now on.
    private(set) var connected = false

    /// Handles messages of `kind` from the page with `handler`, in place of any handler it had.
    func handle(_ kind: String, _ handler: @escaping Handler) {
        handlers[kind] = handler
    }

    /// Sends the page a message; until it has said hello, it is dropped.
    func send(_ kind: String, _ data: Any? = nil) {
        post(kind, data, id: nil)
    }

    /// Asks the page; `answer` gets its answer.
    func request(_ kind: String, _ data: Any? = nil, answer: @escaping (Any?) -> Void) {
        let id = nextId
        nextId += 1
        waiting[id] = answer
        post(kind, data, id: id)
    }

    /// The page is gone: nothing more goes to it until it says hello again.
    func disconnect() {
        connected = false
        waiting.removeAll()
    }

    func userContentController(_ controller: WKUserContentController, didReceive message: WKScriptMessage) {
        guard message.frameInfo.isMainFrame,
              message.frameInfo.securityOrigin.protocol == "app",
              let text = message.body as? String,
              let m = (try? JSONSerialization.jsonObject(with: Data(text.utf8))) as? [String: Any],
              let kind = m["kind"] as? String else { return }
        let id = m["id"] as? Int
        let data = m["data"].flatMap { $0 is NSNull ? nil : $0 }
        if kind == "answer" {
            if let id, let answer = waiting.removeValue(forKey: id) { answer(data) }
            return
        }
        if kind == "hello" {
            // A new page, at the start or after a reload: messages go to it from now on.
            connected = true
            waiting.removeAll()
        }
        guard let handler = handlers[kind] else {
            print("A message from the page of a kind the app doesn't handle: \(kind)")
            if let id { post("answer", nil, id: id) }
            return
        }
        handler(data) { [weak self] answer in
            if let id { self?.post("answer", answer, id: id) }
        }
    }

    private func post(_ kind: String, _ data: Any?, id: Int?) {
        guard connected, let web = webView else { return }
        var m: [String: Any] = ["kind": kind, "data": data ?? NSNull()]
        if let id { m["id"] = id }
        guard JSONSerialization.isValidJSONObject(m),
              let json = try? JSONSerialization.data(withJSONObject: m),
              let text = String(data: json, encoding: .utf8) else {
            print("A message for the page that JSON can't hold: \(kind)")
            return
        }
        web.callAsyncJavaScript("window.engineApp.receive(text)", arguments: ["text": text], in: nil, in: .page)
    }
}
