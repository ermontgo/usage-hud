import AppKit
import SwiftUI

final class SettingsWindow {
    private let window: NSWindow
    private let client: WorkerClient

    init(client: WorkerClient) {
        self.client = client
        window = NSWindow(
            contentRect: NSRect(x: 0, y: 0, width: 420, height: 460),
            styleMask: [.titled, .closable],
            backing: .buffered,
            defer: false)
        window.title = "Usage HUD"
        window.contentView = NSHostingView(rootView: SettingsView(client: client))
        window.center()
    }

    func show() {
        window.makeKeyAndOrderFront(nil)
    }
}

private struct SettingsView: View {
    @ObservedObject var client: WorkerClient
    @State private var apiKey = ""
    @State private var githubToken = ""
    @State private var message = ""

    var body: some View {
        Form {
            Section("Cursor") {
                Text(client.status?.cursorSignedIn == true ? "Signed in" : "Not signed in")
                if let error = client.status?.cursorLoginError {
                    Text(error).foregroundStyle(.red)
                }
                Button("Sign in with Cursor") {
                    if let url = client.startCursorLogin() {
                        NSWorkspace.shared.open(url)
                        message = "Approve the sign-in in the browser. Usage HUD keeps its own session."
                    }
                }
                SecureField("Cloud agent API key", text: $apiKey)
                Button("Save API key") {
                    client.saveCursorApiKey(apiKey)
                    apiKey = ""
                    message = "API key saved in the Keychain."
                }
            }
            Section("Copilot") {
                Text(client.status?.copilotSignedIn == true ? "Signed in" : "Not signed in")
                if let code = client.status?.copilotUserCode {
                    Text("GitHub code \(code)")
                }
                if let error = client.status?.copilotError {
                    Text(error).foregroundStyle(.red)
                }
                Button("Start GitHub device sign-in") {
                    if let device = client.startCopilot() {
                        NSWorkspace.shared.open(device.url)
                        message = "Enter \(device.code) on GitHub."
                    } else {
                        message = "Device sign-in needs USAGEHUD_GITHUB_CLIENT_ID, or paste a token. gh auth token is used when it is already present."
                    }
                }
                SecureField("GitHub token", text: $githubToken)
                Button("Save GitHub token") {
                    client.saveGitHubToken(githubToken)
                    githubToken = ""
                    message = "GitHub token saved in the Keychain."
                }
            }
            Section("Claude") {
                Text(claudeLine)
                Text("Usage HUD reads Claude Code's session and does not refresh it.")
                    .font(.caption)
                    .foregroundStyle(.secondary)
            }
            if !message.isEmpty {
                Text(message).font(.callout)
            }
            if let error = client.lastError {
                Text(error).foregroundStyle(.red)
            }
        }
        .formStyle(.grouped)
        .padding()
    }

    private var claudeLine: String {
        switch client.status?.claude {
        case "ok":
            return "Claude Code session found"
        case "expired":
            return "Claude Code session expired. Open Claude Code."
        case "api-key":
            return "API key login. No plan windows."
        default:
            return "Claude Code is not signed in"
        }
    }
}
