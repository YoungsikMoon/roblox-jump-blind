import AppKit
import SwiftUI
import UserNotifications

private let playerID = "com.roblox.RobloxPlayer"
private let releases = URL(string: "https://github.com/YoungsikMoon/roblox-jump-blind/releases/latest")!

private enum JumpState: Equatable {
    case off, permission, missing, waiting, sent(String), failed

    var description: String {
        switch self {
        case .off: return "OFF"
        case .permission: return "손쉬운 사용 권한 필요"
        case .missing: return "Roblox 실행 대기"
        case .waiting: return "Roblox를 선택하면 재개"
        case .sent(let time): return "마지막 입력 " + time
        case .failed: return "입력 실패로 중지"
        }
    }
    var mark: (String, NSColor) {
        switch self {
        case .off: return ("minus.circle.fill", .systemRed)
        case .permission, .failed: return ("exclamationmark.circle.fill", .systemRed)
        case .missing, .waiting: return ("pause.circle.fill", .systemOrange)
        case .sent: return ("play.circle.fill", .systemGreen)
        }
    }
}

private struct Jump {
    var enabled = false
    var state = JumpState.off
    var nextInput: TimeInterval = 0
    var lastInput = ""

    mutating func tick(running: Bool, foreground: pid_t?, trusted: Bool, now: TimeInterval,
                       send: (pid_t) -> Bool) {
        guard enabled else { return }
        guard trusted else {
            enabled = false
            state = .permission
            return
        }
        guard running else { state = .missing; return }
        guard let pid = foreground else { state = .waiting; return }
        guard now >= nextInput else { state = .sent(lastInput); return }
        guard send(pid) else {
            enabled = false
            state = .failed
            return
        }
        lastInput = Date().formatted(date: .omitted, time: .standard)
        state = .sent(lastInput)
        nextInput = now + Double.random(in: 2...6)
    }
}

private final class BlindView: NSView {
    var editable = true { didSet { needsDisplay = true } }
    var resizing = false
    override var isFlipped: Bool { true }
    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }

    override func draw(_ dirtyRect: NSRect) {
        NSColor.black.setFill()
        bounds.fill()
        guard editable else { return }
        NSColor.lightGray.set()
        NSBezierPath(ovalIn: CGRect(x: 4, y: 4, width: 16, height: 16)).fill()
        let lines = NSBezierPath()
        lines.lineWidth = 2
        for length: CGFloat in [4, 10, 16] {
            lines.move(to: CGPoint(x: bounds.width - 5 - length, y: bounds.height - 5))
            lines.line(to: CGPoint(x: bounds.width - 5, y: bounds.height - 5 - length))
        }
        lines.stroke()
    }

    override func mouseDown(with event: NSEvent) {
        guard editable, let window = window else { return }
        let p = convert(event.locationInWindow, from: nil)
        let grip = min(36, min(bounds.width, bounds.height) / 2)
        if p.x < grip && p.y < grip {
            window.performDrag(with: event)
        } else {
            resizing = p.x >= bounds.width - grip && p.y >= bounds.height - grip
        }
    }
    override func mouseDragged(with event: NSEvent) {
        guard editable, resizing, let window = window else { return }
        let frame = window.frame
        let mouse = NSEvent.mouseLocation
        let bottom = min(frame.maxY - 32, mouse.y)
        let rect = CGRect(x: frame.minX, y: bottom, width: max(32, mouse.x - frame.minX),
                          height: frame.maxY - bottom)
        window.setFrame(rect, display: true)
    }
    override func mouseUp(with event: NSEvent) { resizing = false }
}

private enum Topic: String, CaseIterable, Identifiable {
    case jump = "자동 점프", blind = "화면 가림막", move = "위치·크기 조절", menu = "메뉴 막대와 종료"
    var id: String { rawValue }
    var hint: String {
        switch self {
        case .jump: return "활성 Roblox 창에 2~6초마다 스페이스를 보냅니다."
        case .blind: return "Roblox가 있는 데스크톱에서만 표시됩니다."
        case .move: return "왼쪽 위 원으로 이동하고 오른쪽 아래 빗금으로 크기를 조절하세요."
        case .menu: return "메뉴 막대 아이콘에서 제어 창을 다시 열 수 있습니다."
        }
    }
    var instructions: String {
        switch self {
        case .jump:
            return """
            자동 점프를 처음 켤 때 손쉬운 사용 권한을 허용하세요.
            시스템 설정에서 RobloxTools를 허용한 뒤 다시 켜세요.

            Roblox를 맨 앞에 띄우고 게임 화면을 클릭하세요.
            가림막을 켜기 전에 실제로 점프하는지 확인하세요.

            다른 창을 선택하거나 Mac을 잠그면 입력이 멈춥니다.
            메뉴 막대의 초록은 입력 중, 노랑은 대기 상태입니다.
            빨간 빼기 표시는 꺼짐, 느낌표는 권한 또는 입력 오류입니다.
            """
        case .blind:
            return """
            게임을 실행하고 화면 가림막을 켜세요.
            위치·크기 조절을 켜고 가릴 부분에 맞추세요.

            Roblox 창이 있는 데스크톱에서만 가림막이 보입니다.
            게임 창을 최소화하면 가림막도 숨겨집니다.
            """
        case .move:
            return """
            왼쪽 위 원을 끌면 가림막이 이동합니다.
            오른쪽 아래 빗금을 끌면 크기가 바뀝니다.

            조절이 끝나면 위치·크기 조절을 꺼서 손잡이를 숨기세요.
            """
        case .menu:
            return """
            창을 숨긴 뒤 Command+Tab으로 Roblox를 선택하세요.
            메뉴 막대 아이콘을 클릭한 뒤 창 열기를 선택하면 돌아옵니다.

            프로그램 종료를 누르면 가림막과 자동 점프가 꺼집니다.
            새 버전 알림을 클릭하면 GitHub 최신 릴리스가 열립니다.
            """
        }
    }
}

private struct Controls: View {
    @ObservedObject var app: Controller
    @State private var help: Topic?

    func hint(_ topic: Topic) -> some View {
        Button { help = topic } label: { Image(systemName: "questionmark.circle") }
            .buttonStyle(.borderless).help(topic.hint).accessibilityLabel(Text(topic.rawValue + " 도움말"))
    }
    func badge(_ value: Bool) -> some View {
        Text(value ? "ON" : "OFF").fontWeight(.semibold).foregroundColor(value ? .green : .red)
            .frame(width: 40)
    }
    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            HStack {
                Toggle("자동 점프", isOn: Binding(get: { app.jump.enabled }, set: app.toggleJump))
                    .frame(width: 140, alignment: .leading)
                hint(.jump)
                badge(app.jump.enabled)
                if app.jump.state != .off { Text(app.jump.state.description).monospacedDigit() }
            }
            if app.jump.state == .permission {
                Button("손쉬운 사용 설정 열기") { app.openPermissions() }
            } else if app.jump.state == .failed {
                Text("Roblox 창을 확인한 뒤 자동 점프를 다시 켜세요.")
            }
            Divider()
            HStack {
                Toggle("화면 가림막", isOn: $app.cover).frame(width: 140, alignment: .leading)
                hint(.blind)
                badge(app.cover)
                Text(app.coverState)
            }
            HStack {
                Toggle("위치·크기 조절", isOn: $app.editable).disabled(!app.cover)
                    .padding(.leading, 16).frame(width: 140, alignment: .leading)
                hint(.move)
            }
            Divider()
            HStack {
                Button("사용법") { help = .jump }
                Spacer()
                Button("메뉴 막대로 숨기기") { app.hideWindow() }.buttonStyle(.borderedProminent)
                hint(.menu)
            }
        }
        .toggleStyle(.checkbox).padding(20).frame(width: 480, alignment: .topLeading)
        .sheet(item: $help) { topic in
            HelpView(selected: topic, close: { help = nil })
        }
    }
}

private struct HelpView: View {
    @State var selected: Topic
    let close: () -> Void
    var body: some View {
        VStack(alignment: .leading, spacing: 16) {
            Picker("사용법", selection: $selected) {
                ForEach(Topic.allCases) { item in Text(item.rawValue).tag(item) }
            }.labelsHidden().pickerStyle(.segmented)
            Text(selected.instructions).lineSpacing(4).frame(maxWidth: .infinity, alignment: .leading)
            Spacer()
            HStack { Spacer(); Button("닫기", action: close).keyboardShortcut(.cancelAction) }
        }.padding(20).frame(width: 510, height: 340)
    }
}

@MainActor private final class Controller: NSObject, NSApplicationDelegate, NSWindowDelegate, ObservableObject, UNUserNotificationCenterDelegate {
    @Published var jump = Jump()
    @Published var cover = false
    @Published var editable = true { didSet { grips.editable = editable } }
    @Published var coverState = ""
    private let grips = BlindView()
    private let blind = NSPanel(contentRect: NSRect(x: 0, y: 0, width: 640, height: 360),
                                styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
    private let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
    private let menuStatus = NSMenuItem()
    private let window = NSWindow(contentRect: .zero, styleMask: [.titled, .closable, .miniaturizable],
                                  backing: .buffered, defer: false)
    private var pendingUp: (event: CGEvent, pid: pid_t)?
    private var version = Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as! String
    private var initializedCover = false

    func applicationDidFinishLaunching(_ notification: Notification) {
        window.title = "Roblox 점프와 가림막"
        window.isReleasedWhenClosed = false
        window.delegate = self
        let content = NSHostingView(rootView: Controls(app: self))
        window.contentView = content
        window.setContentSize(NSSize(width: 480, height: content.fittingSize.height + 42))
        window.center()
        blind.backgroundColor = .black
        blind.hasShadow = false
        blind.hidesOnDeactivate = false
        blind.collectionBehavior = [.moveToActiveSpace, .fullScreenAuxiliary, .ignoresCycle]
        blind.level = .floating
        blind.contentView = grips
        NSWorkspace.shared.notificationCenter.addObserver(self, selector: #selector(spaceChanged),
            name: NSWorkspace.activeSpaceDidChangeNotification, object: nil)
        let menu = NSMenu()
        menu.addItem(menuStatus)
        menu.addItem(.separator())
        menu.addItem(withTitle: "창 열기", action: #selector(showWindow), keyEquivalent: "").target = self
        menu.addItem(withTitle: "프로그램 종료", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q").target = NSApp
        item.menu = menu
        refreshStatus()
        showWindow()
        UNUserNotificationCenter.current().delegate = self
        checkUpdate()
        Timer.scheduledTimer(timeInterval: 6 * 3600, target: self, selector: #selector(checkUpdate), userInfo: nil, repeats: true)
        Timer.scheduledTimer(timeInterval: 0.2, target: self, selector: #selector(tick), userInfo: nil, repeats: true)
    }
    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        showWindow()
        return true
    }
    @objc func showWindow() {
        NSApp.activate(ignoringOtherApps: true)
        window.deminiaturize(nil)
        window.makeKeyAndOrderFront(nil)
    }
    @objc func spaceChanged() { blind.orderOut(nil) }
    func windowDidBecomeKey(_ notification: Notification) { window.level = .floating }
    func windowDidResignKey(_ notification: Notification) { window.level = .normal }
    func hideWindow() {
        window.orderOut(nil)
        if jump.enabled { item.button?.toolTip = "⌘Tab으로 Roblox를 선택하세요" }
    }
    func windowShouldClose(_ sender: NSWindow) -> Bool {
        let alert = NSAlert()
        alert.messageText = "창을 닫을까요?"
        alert.informativeText = "숨기면 설정한 기능이 계속 실행됩니다. 종료하면 두 기능이 모두 꺼집니다."
        alert.addButton(withTitle: "메뉴 막대로 숨기기")
        alert.addButton(withTitle: "프로그램 종료")
        alert.addButton(withTitle: "취소").keyEquivalent = "\u{1b}"
        alert.beginSheetModal(for: sender) { result in
            if result == .alertFirstButtonReturn { self.hideWindow() }
            if result == .alertSecondButtonReturn { NSApp.terminate(nil) }
        }
        return false
    }
    func windowWillMiniaturize(_ notification: Notification) {
        DispatchQueue.main.async { self.hideWindow() }
    }
    func openPermissions() {
        NSWorkspace.shared.open(URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_Accessibility")!)
    }
    func toggleJump(_ enabled: Bool) {
        if enabled && !AXIsProcessTrusted() {
            jump = Jump(enabled: false, state: .permission)
            let prompt = kAXTrustedCheckOptionPrompt.takeUnretainedValue() as String
            AXIsProcessTrustedWithOptions([prompt: true] as CFDictionary)
        } else {
            jump = Jump(enabled: enabled, state: enabled ? .waiting : .off)
        }
        refreshStatus()
    }
    func refreshStatus() {
        let (mark, tint) = jump.state.mark
        item.button?.image = NSImage(systemSymbolName: mark, accessibilityDescription: jump.state.description)
        item.button?.contentTintColor = tint
        let summary = "자동 점프 " + (jump.enabled ? "ON" : "OFF") + (jump.state == .off ? "" : " · " + jump.state.description)
        item.button?.toolTip = summary
        menuStatus.title = summary
    }
    func releaseKey() {
        if let key = pendingUp { key.event.postToPid(key.pid); pendingUp = nil }
    }
    func applicationWillTerminate(_ notification: Notification) { releaseKey() }
    func sendSpace(_ pid: pid_t) -> Bool {
        guard let down = CGEvent(keyboardEventSource: nil, virtualKey: 49, keyDown: true),
              let up = CGEvent(keyboardEventSource: nil, virtualKey: 49, keyDown: false),
              AXIsProcessTrusted(), NSWorkspace.shared.frontmostApplication?.processIdentifier == pid else { return false }
        down.flags = []
        up.flags = []
        pendingUp = (up, pid)
        down.postToPid(pid)
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.1) { self.releaseKey() }
        return true
    }
    @objc func tick() {
        guard jump.enabled || cover || blind.isVisible else { return }
        let games = NSRunningApplication.runningApplications(withBundleIdentifier: playerID)
        let windows = games.isEmpty ? [] : (CGWindowListCopyWindowInfo([.optionOnScreenOnly, .excludeDesktopElements], kCGNullWindowID) as? [[String: Any]] ?? [])
        let ids = Set(games.map { $0.processIdentifier })
        let game = windows.first { entry in
            guard let pid = entry[kCGWindowOwnerPID as String] as? Int32 else { return false }
            return ids.contains(pid) && entry[kCGWindowLayer as String] as? Int == 0
        }
        let pid = game?[kCGWindowOwnerPID as String] as? Int32
        let session = CGSessionCopyCurrentDictionary() as? [String: Any]
        let locked = session?["CGSSessionScreenIsLocked"] as? Bool == true
        let foreground = locked ? nil : NSWorkspace.shared.frontmostApplication?.processIdentifier
        let previous = jump.state
        if jump.enabled {
            var updated = jump
            updated.tick(running: !games.isEmpty, foreground: foreground == pid ? pid : nil,
                         trusted: AXIsProcessTrusted(), now: ProcessInfo.processInfo.systemUptime, send: sendSpace)
            if previous != updated.state || updated.nextInput != jump.nextInput { jump = updated }
        }
        if previous != jump.state { refreshStatus() }
        let visible = cover && game != nil
        let detail = !cover ? "" : games.isEmpty ? "Roblox 실행 대기" : visible ? "표시 중" : "현재 데스크톱에서 숨김"
        if detail != coverState { coverState = detail }
        if visible && !blind.isVisible {
            if !initializedCover {
                blind.center()
                initializedCover = true
            }
            blind.orderFrontRegardless()
            if window.isKeyWindow { window.orderFront(nil) }
        } else if !visible && blind.isVisible { blind.orderOut(nil) }
    }
    @objc func checkUpdate() {
        let url = URL(string: "https://api.github.com/repos/YoungsikMoon/roblox-jump-blind/releases/latest")!
        URLSession.shared.dataTask(with: url) { data, _, _ in
            guard let data = data, let info = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
                  let tag = info["tag_name"] as? String, tag.range(of: #"^v[0-9]+\.[0-9]+\.[0-9]+$"#, options: .regularExpression) != nil else { return }
            DispatchQueue.main.async { self.notifyUpdate(String(tag.dropFirst())) }
        }.resume()
    }
    func notifyUpdate(_ latest: String) {
        guard latest.compare(version, options: .numeric) == .orderedDescending else { return }
        version = latest
        let title = "새 버전 v" + latest
        let menu = item.menu!
        if let old = menu.item(withTag: 10) { menu.removeItem(old) }
        let link = menu.insertItem(withTitle: title + " · GitHub에서 보기", action: #selector(openRelease), keyEquivalent: "", at: 1)
        link.tag = 10
        link.target = self
        let center = UNUserNotificationCenter.current()
        center.requestAuthorization(options: [.alert]) { allowed, _ in
            guard allowed else { return }
            let content = UNMutableNotificationContent()
            content.title = title
            content.body = "클릭하면 GitHub 최신 릴리즈를 엽니다."
            center.add(UNNotificationRequest(identifier: "release", content: content, trigger: nil))
        }
    }
    @objc func openRelease() { NSWorkspace.shared.open(releases) }
    nonisolated func userNotificationCenter(_ center: UNUserNotificationCenter, didReceive response: UNNotificationResponse,
                                             withCompletionHandler done: @escaping () -> Void) {
        if response.actionIdentifier == UNNotificationDefaultActionIdentifier {
            DispatchQueue.main.async { self.openRelease() }
        }
        done()
    }
}

@main struct RobloxTools {
    @MainActor static func main() {
        let app = NSApplication.shared
        app.setActivationPolicy(.accessory)
        if CommandLine.arguments.contains("--self-test") {
            var jump = Jump(enabled: true)
            var sent = 0
            func send(_ pid: pid_t) -> Bool { sent += 1; return pid == 42 }
            jump.tick(running: false, foreground: nil, trusted: true, now: 0, send: send)
            precondition(jump.state == .missing)
            jump.tick(running: true, foreground: nil, trusted: true, now: 1, send: send)
            precondition(jump.state == .waiting && sent == 0)
            jump.tick(running: true, foreground: 42, trusted: true, now: 2, send: send)
            precondition(sent == 1 && (4...8).contains(jump.nextInput))
            let active = jump.state
            jump.tick(running: true, foreground: nil, trusted: true, now: 2.5, send: send)
            precondition(jump.state == .waiting)
            jump.tick(running: true, foreground: 42, trusted: true, now: 3, send: send)
            precondition(jump.state == active && sent == 1)
            jump.tick(running: true, foreground: 42, trusted: false, now: 10, send: send)
            precondition(!jump.enabled && jump.state == .permission && sent == 1)
            jump = Jump(enabled: true)
            jump.tick(running: true, foreground: 42, trusted: true, now: 11, send: { _ in false })
            precondition(!jump.enabled && jump.state == .failed)
            let ui = Controller()
            let view = NSHostingView(rootView: Controls(app: ui))
            precondition(view.fittingSize.width >= 480 && view.fittingSize.height > 0)
            print("macOS controls and simulated jump checks passed")
            return
        }
        let controller = Controller()
        app.delegate = controller
        withExtendedLifetime(controller) { app.run() }
    }
}
