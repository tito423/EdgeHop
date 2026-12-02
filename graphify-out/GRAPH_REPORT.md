# Graph Report - Mouse without Borders  (2026-12-02)

## Corpus Check
- Corpus is ~38,202 words - fits in a single context window. You may not need a graph.

## Summary
- 1059 nodes · 2290 edges · 67 communities (36 shown, 31 thin omitted)
- Extraction: 84% EXTRACTED · 16% INFERRED · 0% AMBIGUOUS · INFERRED: 367 edges (avg confidence: 0.85)
- Token cost: 121,011 input · 0 output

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
- Autostart Task
- Android Network Engine
- Android Pointer & Keys
- Android UI Helpers
- Monitor Edge Geometry
- Android Crypto
- Settings Pages & Cards
- Message Factories & Send
- Android Key Injection
- Windows Frame Cipher
- Modern Buttons
- Windows Input Injection
- Android Gestures
- Android Protocol Messages
- Touchpad Activity
- Click-through Windows
- Message Types Enum
- Android Codec & Edges
- Stack Layout Containers
- Discovery & Pairing Docs
- Sidebar & Nav
- Hero Banner & Toggles
- Binary Writer
- Android App & Share
- Touchpad Text Input
- Solution & Projects
- Device List & Firewall Check
- Binary Reader
- Edges & Key Modifiers
- Android Handshake
- Target-side Input Docs
- Keyboard Layout Translator
- Android Key Mapping
- Touchpad Surface
- Wire Protocol & Scan Docs
- Product Features Docs
- Controller-side Input Docs
- Cursor Ownership Docs
- Encryption Docs
- Seekbar Listener
- Installer & Firewall Docs
- Diagnostics Log
- Gesture Callbacks
- Ping & Resilience Docs
- BUTTON Message
- WHEEL Message

## God Nodes (most connected - your core abstractions)
1. `Node` - 56 edges
2. `MainForm` - 55 edges
3. `Native` - 40 edges
4. `PeerLink` - 36 edges
5. `MainActivity` - 34 edges
6. `Msg` - 32 edges
7. `AppSettings` - 32 edges
8. `Router` - 27 edges
9. `Edge` - 26 edges
10. `Theme` - 25 edges

## Surprising Connections (you probably didn't know these)
- `Edge Crossing Safeguards (corner block, edge push)` --semantically_similar_to--> `No Crossing While Button Held`  [INFERRED] [semantically similar]
  README.md → docs/PROTOCOL.md
- `Scan the Network (active outgoing scan)` --implements--> `Active /24 TCP Scan`  [INFERRED]
  README.md → docs/PROTOCOL.md
- `WH_MOUSE_LL / WH_KEYBOARD_LL Hook Thread` --implements--> `Controller Role`  [INFERRED]
  README.md → docs/PROTOCOL.md
- `EdgeHop` --references--> `EdgeHop Wire Protocol v1`  [EXTRACTED]
  README.md → docs/PROTOCOL.md
- `Edge Crossing Navigation` --implements--> `Cursor Ownership Model`  [INFERRED]
  README.md → docs/PROTOCOL.md

## Import Cycles
- None detected.

## Hyperedges (group relationships)
- **Pairing code to encrypted frame key chain** — docs_protocol_pairing_code_normalization, docs_protocol_master_key, docs_protocol_tcp_handshake, docs_protocol_session_keys, docs_protocol_frame_format, docs_protocol_implicit_nonce_counter [EXTRACTED 1.00]
- **Edge handoff flow between controller and target** — docs_protocol_controller, docs_protocol_target, docs_protocol_enter, docs_protocol_leave, docs_protocol_release, docs_protocol_multi_hop_layouts [EXTRACTED 1.00]
- **Peer finding strategies beyond broadcast discovery** — docs_protocol_discovery_beacon, docs_protocol_unicast_beacon, docs_protocol_redial_last_known, docs_protocol_active_scan, readme_wifi_network_binding [INFERRED 0.85]

## Communities (67 total, 31 thin omitted)

### Community 0 - "Windows Drawing Types"
Cohesion: 0.07
Nodes (20): Edge, Bottom, Left, None, Right, Top, DeviceTile, LayoutCanvas (+12 more)

### Community 1 - "Windows Networking Types"
Cohesion: 0.05
Nodes (26): KeyDerivation, LanAddress, Node, AutoScan, DiscoveryOk, Fingerprint, Id, KnownAddresses (+18 more)

### Community 2 - "Windows Namespaces & Imports"
Cohesion: 0.07
Nodes (14): EdgeHop, EdgeHop.UI, EdgeHop.Core, BtnKind, Chip, Danger, Ghost, Primary (+6 more)

### Community 4 - "Win32 Hooks & Native Structs"
Cohesion: 0.11
Nodes (3): Native, MSG, MSLLHOOKSTRUCT

### Community 5 - "App Settings Model"
Cohesion: 0.07
Nodes (21): AppSettings, Accent, AutoScan, BlockCorners, ClipboardSync, Code, EdgePush, HotkeySwitch (+13 more)

### Community 7 - "CI Build Workflow"
Cohesion: 0.09
Nodes (26): runs-on, steps, jobs, android, windows, name, on, pull_request (+18 more)

### Community 9 - "Tray App & Lifecycle"
Cohesion: 0.09
Nodes (6): Hooks, KeyHandler, MouseHandler, HookProc, AppIcon, TrayApp

### Community 10 - "Dark Context Menus"
Cohesion: 0.09
Nodes (15): DarkMenuRenderer, Colors, CheckBackground, CheckSelectedBackground, ImageMarginGradientBegin, ImageMarginGradientEnd, ImageMarginGradientMiddle, MenuBorder (+7 more)

### Community 11 - "Main Window Shell"
Cohesion: 0.14
Nodes (4): MainForm, CreateParams, InputBox, Text

### Community 12 - "Encrypted Peer Link"
Cohesion: 0.11
Nodes (14): PeerLink, Id, Initiator, IsClosed, Name, Os, Remote, RttMs (+6 more)

### Community 13 - "Input Router Core"
Cohesion: 0.17
Nodes (4): KBDLLHOOKSTRUCT, Router, ControllerId, RemoteId

### Community 14 - "Autostart Task"
Cohesion: 0.18
Nodes (5): StartWithWindows, Autostart, Firewall, IsElevated, Program

### Community 18 - "Monitor Edge Geometry"
Cohesion: 0.25
Nodes (4): MONITORINFO, POINT, RECT, Screens

### Community 20 - "Settings Pages & Cards"
Cohesion: 0.30
Nodes (6): Card, Fill, HeaderH, Stroke, HBox, Lbl

### Community 21 - "Message Factories & Send"
Cohesion: 0.15
Nodes (5): Msg, EdgeValue, KeyExtended, KeyUp, Mods

### Community 24 - "Modern Buttons"
Cohesion: 0.16
Nodes (3): ModernButton, Glyph, Kind

### Community 25 - "Windows Input Injection"
Cohesion: 0.26
Nodes (5): Injector, INPUT, InputUnion, KEYBDINPUT, MOUSEINPUT

### Community 29 - "Click-through Windows"
Cohesion: 0.15
Nodes (7): CursorSink, CreateParams, ShowWithoutActivation, SwitchToast, CreateParams, Glyph, ShowWithoutActivation

### Community 31 - "Message Types Enum"
Cohesion: 0.15
Nodes (13): MsgType, Button, Clipboard, Enter, Hello, Key, LayoutHint, Leave (+5 more)

### Community 32 - "Android Codec & Edges"
Cohesion: 0.18
Nodes (5): Codec, Edge, Mods, Os, T

### Community 33 - "Stack Layout Containers"
Cohesion: 0.21
Nodes (4): Page, InnerWidth, VBox, InnerWidth

### Community 34 - "Discovery & Pairing Docs"
Cohesion: 0.20
Nodes (12): Discovery Beacon (plaintext JSON), Pairing-code Fingerprint (fp), Master Key (PBKDF2-HMAC-SHA256, 100k), Pairing Code Normalization, Unicast Beacon Reply, AP/Client Isolation, Connection & Diagnostics Page, EDGEHOP_LOG Diagnostics Log (+4 more)

### Community 35 - "Sidebar & Nav"
Cohesion: 0.22
Nodes (5): Brand, Gfx, NavButton, Glyph, Selected

### Community 36 - "Hero Banner & Toggles"
Cohesion: 0.18
Nodes (8): HeroBanner, Chips, State, Subtitle, Title, ToggleRow, Checked, TextWidth

### Community 40 - "Solution & Projects"
Cohesion: 0.24
Nodes (7): net10.0-windows, net10.0, Microsoft.NET.Sdk, Microsoft.NET.Sdk, EdgeHop.Probe, net10.0, Microsoft.NET.Sdk

### Community 41 - "Device List & Firewall Check"
Cohesion: 0.24
Nodes (5): DeviceList, EmptyText, Gap, RowH, DeviceRow

### Community 43 - "Edges & Key Modifiers"
Cohesion: 0.20
Nodes (8): EdgeExt, KeyMods, Alt, Caps, Ctrl, None, Shift, Win

### Community 45 - "Target-side Input Docs"
Cohesion: 0.25
Nodes (9): Edge and Position Encoding, ENTER (0x20), LEAVE (0x21), Target Role, Android AccessibilityService, Android Overlay Pointer, dispatchGesture Tap/Drag Injection, Accessibility InputMethod Typing (Android 13+) (+1 more)

### Community 46 - "Keyboard Layout Translator"
Cohesion: 0.22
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

## Knowledge Gaps
- **164 isolated node(s):** `Enabled`, `net10.0`, `Microsoft.NET.Sdk`, `Id`, `Name` (+159 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 315 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **31 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `Node` connect `Windows Networking Types` to `Windows Drawing Types`, `Windows Namespaces & Imports`, `Hero Banner & Toggles`, `Tray App & Lifecycle`, `Main Window Shell`, `Encrypted Peer Link`, `Input Router Core`, `Message Factories & Send`, `Windows Frame Cipher`?**
  _High betweenness centrality (0.167) - this node is a cross-community bridge._
- **What connects `Enabled`, `net10.0`, `Microsoft.NET.Sdk` to the rest of the system?**
  _164 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Windows Drawing Types` be split into smaller, more focused modules?**
  _Cohesion score 0.06661442006269593 - nodes in this community are weakly interconnected._
- **Why does `MainForm` connect `Main Window Shell` to `Windows Drawing Types`, `Windows Networking Types`, `Windows Namespaces & Imports`, `Sidebar & Nav`, `Hero Banner & Toggles`, `App Settings Model`, `Stack Layout Containers`, `Device List & Firewall Check`, `Tray App & Lifecycle`, `Input Router Core`, `Autostart Task`, `Settings Pages & Cards`, `Message Factories & Send`, `Modern Buttons`, `Click-through Windows`?**
  _High betweenness centrality (0.147) - this node is a cross-community bridge._
- **Should `Windows Networking Types` be split into smaller, more focused modules?**
  _Cohesion score 0.054098360655737705 - nodes in this community are weakly interconnected._
- **Why does `PeerLink` connect `Encrypted Peer Link` to `Windows Networking Types`, `Windows Namespaces & Imports`, `Hero Banner & Toggles`, `App Settings Model`, `Device List & Firewall Check`, `Input Router Core`, `Monitor Edge Geometry`, `Message Factories & Send`, `Windows Frame Cipher`, `Windows Input Injection`?**
  _High betweenness centrality (0.098) - this node is a cross-community bridge._
- **Should `Windows Namespaces & Imports` be split into smaller, more focused modules?**
  _Cohesion score 0.06748911465892599 - nodes in this community are weakly interconnected._