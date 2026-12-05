# Graph Report - Mouse without Borders  (2026-12-05)

## Corpus Check
- 49 files · ~38,401 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 16 file(s) not represented in the graph (top: (none) 4, .xml 4, .properties 2)

## Summary
- 1069 nodes · 2294 edges · 67 communities (35 shown, 32 thin omitted)
- Extraction: 84% EXTRACTED · 16% INFERRED · 0% AMBIGUOUS · INFERRED: 367 edges (avg confidence: 0.85)
- Token cost: 121,011 input · 0 output

## Graph Freshness
- Built from commit: `1fca6769`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- Windows Drawing Types
- Windows Networking Types
- Windows Namespaces & Imports
- Win32 Hooks & Native Structs
- App Settings Model
- Android Main Screen
- CI Build Workflow
- Android Input Service
- Tray App & Lifecycle
- Dark Context Menus
- Main Window Shell
- Encrypted Peer Link
- Input Router Core
- Autostart
- Android Network Engine
- Android Pointer & Keys
- Android UI Helpers
- Monitor Edge Geometry
- Android Crypto
- Settings Pages & Cards
- Message Factories & Send
- Keys
- Windows Frame Cipher
- Modern Buttons
- Windows Input Injection
- Android Gestures
- DeviceList
- TouchpadActivity.kt
- Gestures.kt
- Message Types Enum
- KeyMods
- Stack Layout Containers
- Discovery & Pairing Docs
- Controls.cs
- Binary Writer
- Android App & Share
- TASK_FOLLOWUP.md
- Solution & Projects
- TrayApp
- Binary Reader
- PeerLink.Handshake
- Android Handshake
- Target-side Input Docs
- KeyTranslator
- Wire Protocol & Scan Docs
- Product Features Docs
- Controller-side Input Docs
- Cursor Ownership Docs
- Encryption Docs
- Seekbar Listener
- Installer & Firewall Docs
- Ping & Resilience Docs
- Firewall
- BUTTON Message
- WHEEL Message
- BtnKind
- Program.Main
- DeviceOs

## God Nodes (most connected - your core abstractions)
1. `Node` - 56 edges
2. `MainForm` - 55 edges
3. `Native` - 40 edges
4. `MainActivity` - 34 edges
5. `AppSettings` - 32 edges
6. `Msg` - 30 edges
7. `PeerLink` - 29 edges
8. `Router` - 27 edges
9. `Theme` - 25 edges
10. `EdgeHopService` - 24 edges

## Surprising Connections (you probably didn't know these)
- `Edge Crossing Safeguards (corner block, edge push)` --semantically_similar_to--> `No Crossing While Button Held`  [INFERRED] [semantically similar]
  README.md → docs/PROTOCOL.md
- `Scan the Network (active outgoing scan)` --implements--> `Active /24 TCP Scan`  [INFERRED]
  README.md → docs/PROTOCOL.md
- `WH_MOUSE_LL / WH_KEYBOARD_LL Hook Thread` --implements--> `Controller Role`  [INFERRED]
  README.md → docs/PROTOCOL.md
- `AP/Client Isolation` --conceptually_related_to--> `Discovery Beacon (plaintext JSON)`  [INFERRED]
  README.md → docs/PROTOCOL.md
- `Pairing Code` --conceptually_related_to--> `Pairing-code Fingerprint (fp)`  [INFERRED]
  README.md → docs/PROTOCOL.md

## Import Cycles
- None detected.

## Hyperedges (group relationships)
- **Edge handoff flow between controller and target** — docs_protocol_controller, docs_protocol_target, docs_protocol_enter, docs_protocol_leave, docs_protocol_release, docs_protocol_multi_hop_layouts [EXTRACTED 1.00]
- **Pairing code to encrypted frame key chain** — docs_protocol_pairing_code_normalization, docs_protocol_master_key, docs_protocol_tcp_handshake, docs_protocol_session_keys, docs_protocol_frame_format, docs_protocol_implicit_nonce_counter [EXTRACTED 1.00]
- **Peer finding strategies beyond broadcast discovery** — docs_protocol_discovery_beacon, docs_protocol_unicast_beacon, docs_protocol_redial_last_known, docs_protocol_active_scan, readme_wifi_network_binding [INFERRED 0.85]

## Communities (67 total, 32 thin omitted)

### Community 0 - "Windows Drawing Types"
Cohesion: 0.07
Nodes (15): DeviceTile, LayoutCanvas, CenterRect, StripRect, HeaderH, SliderRow, Frac, Track (+7 more)

### Community 1 - "Windows Networking Types"
Cohesion: 0.06
Nodes (26): KeyDerivation, LanAddress, Node, AutoScan, DiscoveryOk, Fingerprint, Id, KnownAddresses (+18 more)

### Community 2 - "Windows Namespaces & Imports"
Cohesion: 0.06
Nodes (10): EdgeHop, EdgeHop.UI, EdgeHop.Core, CursorSink, CreateParams, ShowWithoutActivation, SwitchToast, CreateParams (+2 more)

### Community 4 - "Win32 Hooks & Native Structs"
Cohesion: 0.12
Nodes (3): Native, KBDLLHOOKSTRUCT, RECT

### Community 5 - "App Settings Model"
Cohesion: 0.09
Nodes (21): AppSettings, Accent, AutoScan, BlockCorners, ClipboardSync, Code, EdgePush, HotkeySwitch (+13 more)

### Community 7 - "CI Build Workflow"
Cohesion: 0.09
Nodes (26): runs-on, steps, jobs, android, windows, name, on, pull_request (+18 more)

### Community 9 - "Tray App & Lifecycle"
Cohesion: 0.12
Nodes (6): Diag, Enabled, Hooks, KeyHandler, MouseHandler, HookProc

### Community 10 - "Dark Context Menus"
Cohesion: 0.09
Nodes (15): DarkMenuRenderer, Colors, CheckBackground, CheckSelectedBackground, ImageMarginGradientBegin, ImageMarginGradientEnd, ImageMarginGradientMiddle, MenuBorder (+7 more)

### Community 12 - "Encrypted Peer Link"
Cohesion: 0.14
Nodes (10): PeerLink, Id, Initiator, IsClosed, Name, Os, Remote, RttMs (+2 more)

### Community 13 - "Input Router Core"
Cohesion: 0.22
Nodes (3): Router, ControllerId, RemoteId

### Community 18 - "Monitor Edge Geometry"
Cohesion: 0.14
Nodes (12): Edge, Bottom, Left, None, Right, Top, EdgeExt, MONITORINFO (+4 more)

### Community 20 - "Settings Pages & Cards"
Cohesion: 0.23
Nodes (7): Card, Fill, Stroke, HBox, InputBox, Text, Lbl

### Community 21 - "Message Factories & Send"
Cohesion: 0.17
Nodes (5): Msg, EdgeValue, KeyExtended, KeyUp, Mods

### Community 22 - "Keys"
Cohesion: 0.10
Nodes (3): KeyMap, Keys, RemoteConnection

### Community 24 - "Modern Buttons"
Cohesion: 0.15
Nodes (3): ModernButton, Glyph, Kind

### Community 25 - "Windows Input Injection"
Cohesion: 0.24
Nodes (5): Injector, INPUT, InputUnion, KEYBDINPUT, MOUSEINPUT

### Community 27 - "DeviceList"
Cohesion: 0.22
Nodes (5): DeviceList, EmptyText, Gap, RowH, DeviceRow

### Community 28 - "TouchpadActivity.kt"
Cohesion: 0.05
Nodes (8): Codec, Edge, Mods, Msg, Os, T, TouchpadActivity, Pad

### Community 31 - "Message Types Enum"
Cohesion: 0.15
Nodes (13): MsgType, Button, Clipboard, Enter, Hello, Key, LayoutHint, Leave (+5 more)

### Community 32 - "KeyMods"
Cohesion: 0.25
Nodes (7): KeyMods, Alt, Caps, Ctrl, None, Shift, Win

### Community 33 - "Stack Layout Containers"
Cohesion: 0.21
Nodes (4): Page, InnerWidth, VBox, InnerWidth

### Community 34 - "Discovery & Pairing Docs"
Cohesion: 0.20
Nodes (12): Discovery Beacon (plaintext JSON), Pairing-code Fingerprint (fp), Master Key (PBKDF2-HMAC-SHA256, 100k), Pairing Code Normalization, Unicast Beacon Reply, AP/Client Isolation, Connection & Diagnostics Page, EDGEHOP_LOG Diagnostics Log (+4 more)

### Community 36 - "Controls.cs"
Cohesion: 0.10
Nodes (18): Brand, Gfx, HeroBanner, Chips, State, Subtitle, Title, HeroState (+10 more)

### Community 40 - "Solution & Projects"
Cohesion: 0.24
Nodes (6): net10.0-windows, net10.0, Microsoft.NET.Sdk, Microsoft.NET.Sdk, net10.0, Microsoft.NET.Sdk

### Community 45 - "Target-side Input Docs"
Cohesion: 0.25
Nodes (9): Edge and Position Encoding, ENTER (0x20), LEAVE (0x21), Target Role, Android AccessibilityService, Android Overlay Pointer, dispatchGesture Tap/Drag Injection, Accessibility InputMethod Typing (Android 13+) (+1 more)

### Community 46 - "KeyTranslator"
Cohesion: 0.18
Nodes (6): KeyTranslator, Alt, Ctrl, Mods, Shift, Win

### Community 49 - "Wire Protocol & Scan Docs"
Cohesion: 0.25
Nodes (7): Active /24 TCP Scan, EdgeHop Wire Protocol v1, Re-dial Last Known Address, TCP 47801 Encrypted Control Link, UDP 47800 Discovery, EdgeHop.Probe Test Device, Remembered Last Address

### Community 50 - "Product Features Docs"
Cohesion: 0.29
Nodes (7): CLIPBOARD (0x30), EdgeHop Android App (~80 KB, zero deps), Bidirectional Control, EdgeHop, Shared Clipboard, Phone as Touchpad + Keyboard Mode, Android Wi-Fi Network Binding

### Community 51 - "Controller-side Input Docs"
Cohesion: 0.29
Nodes (8): Controller Role, KEY (0x13), MOVE (0x10), RELEASE (0x22), Hotkeys (Ctrl+Alt+Home, Ctrl+Alt+Arrows, Alt+Shift), Layout-aware Keyboard Forwarding, WH_MOUSE_LL / WH_KEYBOARD_LL Hook Thread, Movement Coalescing

### Community 52 - "Cursor Ownership Docs"
Cohesion: 0.33
Nodes (4): LAYOUT_HINT (0x31), Multi-hop Layouts (laptop to laptop to phone), Drag-and-drop Device Layout, Edge Crossing Navigation

### Community 53 - "Encryption Docs"
Cohesion: 0.40
Nodes (5): AES-256-GCM Frame Format, HELLO (0x01), Directional Session Keys (key_i2r / key_r2i), TCP Handshake (EHOP + nonce), AES-256-GCM Encryption with Per-session Keys

### Community 55 - "Installer & Firewall Docs"
Cohesion: 0.60
Nodes (5): EdgeHop Task Scheduler Logon Task (Administrator), Windows Firewall Rules, EdgeHop-win-x64.exe Portable Build, EdgeHop.exe --register / --unregister, EdgeHop-Setup.exe Installer

### Community 59 - "Ping & Resilience Docs"
Cohesion: 0.67
Nodes (3): PING (0x02), PONG (0x03), Connection Resilience (ping, auto-reconnect)

### Community 67 - "BtnKind"
Cohesion: 0.33
Nodes (6): BtnKind, Chip, Danger, Ghost, Primary, Secondary

### Community 70 - "DeviceOs"
Cohesion: 0.50
Nodes (4): DeviceOs, Android, Unknown, Windows

## Knowledge Gaps
- **164 isolated node(s):** `EmptyText`, `Frac`, `Value`, `Accent`, `Accent2` (+159 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 322 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **32 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `Node` connect `Windows Networking Types` to `Windows Drawing Types`, `Windows Namespaces & Imports`, `Controls.cs`, `Win32 Hooks & Native Structs`, `TrayApp`, `PeerLink.Handshake`, `Main Window Shell`, `Input Router Core`, `Encrypted Peer Link`, `Windows Frame Cipher`, `DeviceList`?**
  _High betweenness centrality (0.155) - this node is a cross-community bridge._
- **What connects `EmptyText`, `Frac`, `Value` to the rest of the system?**
  _164 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Windows Drawing Types` be split into smaller, more focused modules?**
  _Cohesion score 0.06556948798328109 - nodes in this community are weakly interconnected._
- **Why does `MainForm` connect `Main Window Shell` to `Windows Drawing Types`, `Windows Networking Types`, `Windows Namespaces & Imports`, `Router.PublishLayout`, `Controls.cs`, `App Settings Model`, `Stack Layout Containers`, `TrayApp`, `Input Router Core`, `Settings Pages & Cards`, `Modern Buttons`, `DeviceList`?**
  _High betweenness centrality (0.141) - this node is a cross-community bridge._
- **Should `Windows Networking Types` be split into smaller, more focused modules?**
  _Cohesion score 0.056866303690260134 - nodes in this community are weakly interconnected._
- **Why does `PeerLink` connect `Encrypted Peer Link` to `Windows Networking Types`, `Windows Namespaces & Imports`, `Controls.cs`, `DeviceOs`, `PeerLink.Handshake`, `Message Factories & Send`, `Windows Frame Cipher`, `DeviceList`?**
  _High betweenness centrality (0.098) - this node is a cross-community bridge._
- **Should `Windows Namespaces & Imports` be split into smaller, more focused modules?**
  _Cohesion score 0.05868118572292801 - nodes in this community are weakly interconnected._