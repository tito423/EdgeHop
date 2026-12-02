# EdgeHop wire protocol (v1)

Every EdgeHop device (Windows or Android) speaks the same protocol, so any device can
control any other one.

## Ports

| Port  | Transport | Purpose                                  |
|-------|-----------|------------------------------------------|
| 47800 | UDP       | Discovery beacons (LAN broadcast, every 2 s) |
| 47801 | TCP       | Encrypted control link (one per device pair) |

## Discovery beacon (UDP, plaintext JSON)

```json
{"p":"edgehop","v":1,"id":"<device id>","n":"<name>","os":1,"port":47801,"fp":"A1B2C3D4"}
```

* `os`: 1 = Windows, 2 = Android.
* `fp`: first 4 bytes (hex) of `HMAC-SHA256(master, "EdgeHop/fp")`. Devices only auto-connect
  to devices with the same fingerprint (the same pairing code). The beacon reveals nothing
  usable about the code itself.
* The device with the lexicographically **smaller id** opens the TCP link. If a device has
  been seen for more than 5 s without a link, the larger one connects too (asymmetric firewalls).
* A device that hears a beacon with its own fingerprint but has no link to that device yet
  answers with a **unicast** beacon to the sender (at most every 1.5 s per address). Many
  routers do not forward broadcasts between their 2.4 and 5 GHz bands, and phones drop
  broadcasts while saving power; unicast still gets through.
* Beacons are also sent unicast to every manually entered address and to the last known
  address of every device the sender was paired with.

## Finding devices without discovery

Discovery is best effort. Implementations additionally:

* re-dial the last known address of every paired device every ~10 s while not linked;
* run an **active scan**: an outgoing TCP connect to port 47801 on every host of the local
  /24 (or smaller) subnet, 600 ms timeout, ~64 in parallel, followed by the normal
  handshake. Windows runs it once a minute while nothing is connected (and on demand);
  Android only on demand or while its app screen is open. Because the connection is
  *outgoing*, it works even when the scanning device's own firewall (for example a
  third-party antivirus firewall on the PC) drops incoming traffic. A handshake that fails
  with a pairing-code mismatch is reported to the user ("EdgeHop found at x.x.x.x, but the
  pairing code differs").

## Keys

```
code      = pairing code, keep only [A-Z0-9] after upper-casing ("k7q4-m2xp" -> "K7Q4M2XP")
master    = PBKDF2-HMAC-SHA256(code, salt="EdgeHop.v1", iterations=100000, len=32)
```

## TCP handshake

1. Both sides immediately send 24 bytes in clear: `"EHOP"` + `0x01` (version) + 3 zero bytes + 16 random bytes (nonce).
2. `I` = initiator (the side that called connect), `R` = responder.
   ```
   key_i2r = HMAC-SHA256(master, "EdgeHop/i2r" || nonce_I || nonce_R)
   key_r2i = HMAC-SHA256(master, "EdgeHop/r2i" || nonce_I || nonce_R)
   ```
3. The first encrypted frame in each direction must be `HELLO`. If it fails to decrypt, the
   pairing codes differ and the link is closed.

## Frames

```
u32 BE length | AES-256-GCM ciphertext | 16-byte tag
```

The nonce is implicit: 4 zero bytes + u64 BE counter, starting at 0 and incremented for every
frame, separately per direction. A wrong counter means a failed tag, so replayed or reordered
frames are rejected.

## Messages (plaintext inside a frame, big-endian)

`str` = u32 byte length + UTF-8.

| Type | Name        | Payload |
|------|-------------|---------|
| 0x01 | HELLO       | str id, str name, u8 os, u16 screenW, u16 screenH |
| 0x02 | PING        | i64 timestamp (ms) |
| 0x03 | PONG        | i64 timestamp echoed |
| 0x10 | MOVE        | i16 dx, i16 dy (relative, in the controller's pixels) |
| 0x11 | BUTTON      | u8 button (1 left, 2 right, 3 middle, 4 X1/back, 5 X2/forward), u8 down |
| 0x12 | WHEEL       | i16 vertical, i16 horizontal (120 = one notch, positive = up/right) |
| 0x13 | KEY         | u16 vk (Windows virtual-key), u16 scan, u8 flags (bit0 key-up, bit1 extended), u16 mods (1 shift, 2 ctrl, 4 alt, 8 win, 16 caps-lock on), str text |
| 0x20 | ENTER       | u8 edge, u16 pos, str neighborId |
| 0x21 | LEAVE       | str targetId, u8 edge, u16 pos |
| 0x22 | RELEASE     | (empty) |
| 0x30 | CLIPBOARD   | str text |
| 0x31 | LAYOUT_HINT | u8 edge, u8 set (1 = "I am on this edge of your screen", 0 = removed) |

Edges: 0 left, 1 right, 2 top, 3 bottom, 255 none. `pos` is the position along the edge,
0..65535 = 0..100 %.

`KEY.text` is the character the key produces on the **controller's** active keyboard layout
(so Arabic typed on a laptop arrives as Arabic on a phone). It is empty for key-up, for
non-printing keys and while Ctrl/Alt/Win are held. A KEY with `vk = 0` is text-only input.

## Who owns the cursor

* The **controller** is the device whose physical mouse/keyboard is used. It blocks its local
  input and streams MOVE/BUTTON/WHEEL/KEY to exactly one **target**.
* When the controller's own pointer hits a screen edge that has a neighbour, it sends
  `ENTER(edge-on-target, pos, neighborId = itself)` to that neighbour and starts streaming.
* The target moves its own cursor. When that cursor pushes past one of its edges, it picks
  the destination from its own layout (or, if it has none for that edge, the device it
  entered from) and sends `LEAVE(destination, edge-on-destination, pos)` to the controller.
* The controller then either takes the pointer back (`destination == controller`) or sends
  `ENTER` to the new target. Multi-hop layouts (laptop to laptop to phone) work this way.
* `RELEASE` tells a target that it lost control (hotkey, disconnect, switch). The target
  releases every key and button it is still holding.
* No crossing happens while a mouse button is held (no half-finished drags).
