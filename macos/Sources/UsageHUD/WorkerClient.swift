import Combine
import Foundation

struct UsageWindow: Decodable {
    var name: String
    var percentUsed: Double
    var resetsAt: String?
}

struct UsageMeter: Decodable {
    var percentUsed: Double?
    var summary: String
    var freshness: String
    var detail: String?
    var resetsAt: String?
    var windows: [UsageWindow]
    var configured: Bool

    init(percentUsed: Double?, summary: String, freshness: String, detail: String?, resetsAt: String?, windows: [UsageWindow], configured: Bool = true) {
        self.percentUsed = percentUsed
        self.summary = summary
        self.freshness = freshness
        self.detail = detail
        self.resetsAt = resetsAt
        self.windows = windows
        self.configured = configured
    }

    init(from decoder: Decoder) throws {
        let container = try decoder.container(keyedBy: CodingKeys.self)
        percentUsed = try container.decodeIfPresent(Double.self, forKey: .percentUsed)
        summary = try container.decodeIfPresent(String.self, forKey: .summary) ?? "…"
        freshness = Self.label(container, .freshness, names: ["Live", "Cached", "Stale", "Error"])
        detail = try container.decodeIfPresent(String.self, forKey: .detail)
        resetsAt = try container.decodeIfPresent(String.self, forKey: .resetsAt)
        windows = try container.decodeIfPresent([UsageWindow].self, forKey: .windows) ?? []
        configured = try container.decodeIfPresent(Bool.self, forKey: .configured) ?? (summary != "Sign in")
    }

    private enum CodingKeys: String, CodingKey {
        case percentUsed, summary, freshness, detail, resetsAt, windows, configured
    }

    private static func label(_ container: KeyedDecodingContainer<CodingKeys>, _ key: CodingKeys, names: [String]) -> String {
        if let text = try? container.decode(String.self, forKey: key) {
            return text
        }
        if let number = try? container.decode(Int.self, forKey: key), names.indices.contains(number) {
            return names[number]
        }
        return "Error"
    }
}

struct AgentCard: Decodable, Identifiable {
    var id: String
    var name: String
    var state: String
    var updatedAt: String
    var url: String?

    init(from decoder: Decoder) throws {
        let container = try decoder.container(keyedBy: CodingKeys.self)
        id = try container.decode(String.self, forKey: .id)
        name = try container.decodeIfPresent(String.self, forKey: .name) ?? "Agent"
        state = Self.label(container, .state, names: ["Running", "Completed"])
        updatedAt = try container.decodeIfPresent(String.self, forKey: .updatedAt) ?? ""
        url = try container.decodeIfPresent(String.self, forKey: .url)
    }

    private enum CodingKeys: String, CodingKey {
        case id, name, state, updatedAt, url
    }

    private static func label(_ container: KeyedDecodingContainer<CodingKeys>, _ key: CodingKeys, names: [String]) -> String {
        if let text = try? container.decode(String.self, forKey: key) {
            return text
        }
        if let number = try? container.decode(Int.self, forKey: key), names.indices.contains(number) {
            return names[number]
        }
        return names[0]
    }
}

struct Snapshot: Decodable {
    var cursor: UsageMeter
    var copilot: UsageMeter
    var claude: UsageMeter
    var agents: [AgentCard]
    var headline: String?
    var showAgents: Bool

    init(cursor: UsageMeter, copilot: UsageMeter, claude: UsageMeter, agents: [AgentCard], headline: String?, showAgents: Bool) {
        self.cursor = cursor
        self.copilot = copilot
        self.claude = claude
        self.agents = agents
        self.headline = headline
        self.showAgents = showAgents
    }

    init(from decoder: Decoder) throws {
        let container = try decoder.container(keyedBy: CodingKeys.self)
        cursor = try container.decode(UsageMeter.self, forKey: .cursor)
        copilot = try container.decode(UsageMeter.self, forKey: .copilot)
        claude = try container.decode(UsageMeter.self, forKey: .claude)
        agents = try container.decodeIfPresent([AgentCard].self, forKey: .agents) ?? []
        headline = try container.decodeIfPresent(String.self, forKey: .headline)
        showAgents = try container.decodeIfPresent(Bool.self, forKey: .showAgents) ?? false
    }

    private enum CodingKeys: String, CodingKey {
        case cursor, copilot, claude, agents, headline, showAgents
    }
}

struct AuthStatus: Decodable {
    var cursorSignedIn: Bool
    var cursorApiKeySet: Bool
    var copilotSignedIn: Bool
    var claude: String
    var cursorLoginUrl: String?
    var cursorLoginError: String?
    var copilotUserCode: String?
    var copilotVerificationUri: String?
    var copilotError: String?
}

final class WorkerClient: ObservableObject {
    @Published private(set) var ready = false
    @Published private(set) var snapshot = Snapshot(
        cursor: UsageMeter(percentUsed: nil, summary: "…", freshness: "Error", detail: nil, resetsAt: nil, windows: [], configured: false),
        copilot: UsageMeter(percentUsed: nil, summary: "…", freshness: "Error", detail: nil, resetsAt: nil, windows: [], configured: false),
        claude: UsageMeter(percentUsed: nil, summary: "…", freshness: "Error", detail: nil, resetsAt: nil, windows: [], configured: false),
        agents: [],
        headline: nil,
        showAgents: false)
    @Published private(set) var status: AuthStatus?
    @Published private(set) var lastError: String?
    private var process: Process?
    private var token = ""
    private var baseURL: URL?
    private let decoder = JSONDecoder()

    func start() {
        if !health() {
            launchWorker()
        }
        refresh()
    }

    func stop() {
        process?.terminate()
    }

    func refresh() {
        guard let baseURL else {
            _ = health()
            return
        }
        switch get("/snapshot", base: baseURL) as Result<Snapshot, Error> {
        case .success(let next):
            snapshot = next
            ready = true
            lastError = nil
        case .failure(let error):
            lastError = "Could not read the usage snapshot. \(error.localizedDescription)"
        }
        status = try? get("/status", base: baseURL).get()
    }

    func startCursorLogin() -> URL? {
        guard let baseURL, let response: LoginResponse = post("/cursor/login", base: baseURL) else {
            return nil
        }
        return URL(string: response.url)
    }

    func saveCursorApiKey(_ value: String) {
        put("/cursor/api-key", value: value)
    }

    func startCopilot() -> (code: String, url: URL)? {
        guard let baseURL, let response: DeviceResponse = post("/copilot/device", base: baseURL) else {
            return nil
        }
        guard let url = URL(string: response.verificationUri) else {
            return nil
        }
        return (response.userCode, url)
    }

    func saveGitHubToken(_ value: String) {
        put("/copilot/token", value: value)
    }

    private func health() -> Bool {
        guard let endpoint = readEndpoint() else {
            return false
        }
        token = endpoint.token
        baseURL = URL(string: "http://127.0.0.1:\(endpoint.port)")
        guard let baseURL else {
            return false
        }
        let ok = try? (get("/health", base: baseURL) as Result<Health, Error>).get()
        return ok?.ok == true
    }

    private func launchWorker() {
        guard let url = workerURL() else {
            lastError = "Hud.Worker was not found next to Usage HUD."
            return
        }
        let process = Process()
        process.executableURL = url
        process.environment = ProcessInfo.processInfo.environment
        do {
            try process.run()
            self.process = process
        } catch {
            lastError = "Could not start Hud.Worker."
            return
        }

        let deadline = Date().addingTimeInterval(8)
        while Date() < deadline {
            if health() {
                return
            }
            Thread.sleep(forTimeInterval: 0.2)
        }
        lastError = "Hud.Worker did not open a local port."
    }

    private func workerURL() -> URL? {
        if let override = ProcessInfo.processInfo.environment["USAGEHUD_WORKER"] {
            let url = URL(fileURLWithPath: override)
            if FileManager.default.isExecutableFile(atPath: url.path) {
                return url
            }
        }
        let sibling = Bundle.main.executableURL?.deletingLastPathComponent().appendingPathComponent("Hud.Worker")
        if let sibling, FileManager.default.isExecutableFile(atPath: sibling.path) {
            return sibling
        }
        return nil
    }

    private func readEndpoint() -> EndpointFile? {
        let url = FileManager.default.homeDirectoryForCurrentUser
            .appendingPathComponent("Library/Application Support/UsageHUD/worker.json")
        guard let data = try? Data(contentsOf: url) else {
            return nil
        }
        return try? decoder.decode(EndpointFile.self, from: data)
    }

    private func get<T: Decodable>(_ path: String, base: URL) -> Result<T, Error> {
        var request = URLRequest(url: endpoint(path, base: base))
        request.setValue("Bearer \(token)", forHTTPHeaderField: "Authorization")
        request.timeoutInterval = 2
        do {
            let data = try send(request)
            return .success(try decoder.decode(T.self, from: data))
        } catch {
            return .failure(error)
        }
    }

    private func post<T: Decodable>(_ path: String, base: URL) -> T? {
        var request = URLRequest(url: endpoint(path, base: base))
        request.httpMethod = "POST"
        request.setValue("Bearer \(token)", forHTTPHeaderField: "Authorization")
        guard let data = try? send(request) else {
            lastError = "The worker rejected the request."
            return nil
        }
        return try? decoder.decode(T.self, from: data)
    }

    private func put(_ path: String, value: String) {
        guard let baseURL else {
            return
        }
        var request = URLRequest(url: endpoint(path, base: baseURL))
        request.httpMethod = "PUT"
        request.setValue("Bearer \(token)", forHTTPHeaderField: "Authorization")
        request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        request.httpBody = try? JSONSerialization.data(withJSONObject: ["value": value])
        _ = try? send(request)
    }

    private func endpoint(_ path: String, base: URL) -> URL {
        var components = URLComponents(url: base, resolvingAgainstBaseURL: false) ?? URLComponents()
        components.path = path
        return components.url ?? base
    }

    private func send(_ request: URLRequest) throws -> Data {
        let semaphore = DispatchSemaphore(value: 0)
        var result: Result<Data, Error> = .failure(URLError(.badServerResponse))
        URLSession.shared.dataTask(with: request) { data, response, error in
            if let error {
                result = .failure(error)
            } else if let data, let http = response as? HTTPURLResponse, (200..<300).contains(http.statusCode) {
                result = .success(data)
            } else {
                result = .failure(URLError(.badServerResponse))
            }
            semaphore.signal()
        }.resume()
        semaphore.wait()
        return try result.get()
    }
}

private struct EndpointFile: Decodable {
    var port: Int
    var token: String
}

private struct Health: Decodable {
    var ok: Bool
}

private struct LoginResponse: Decodable {
    var url: String
}

private struct DeviceResponse: Decodable {
    var userCode: String
    var verificationUri: String
}
