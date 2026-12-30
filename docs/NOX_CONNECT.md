# Nox Connect · Windows Preview

With Nox V8.0 (`0.8.0-connect-preview`), you can hand off individual text snippets between two Windows PCs on a trusted private IPv4 network. Both PCs need the same preview build and direct user access. There is no cloud service involved.

## Pair Two PCs

1. On **both PCs**, open **Settings → Devices → Open Nox Connect** (or search for `connect`).
2. Select each PC's private IPv4 address and click **Start receiving**. If multiple addresses appear, pick the shared private network. If blocked, check **Network mode** under Privacy and verify **Emergency Stop** is off.
3. Copy the full invitation starting with `NOX1` from **PC A** to **PC B**. Alternatively, click **Show QR code**, share only the QR image, and choose **Open QR image** on PC B (PNG/JPEG, max 8 MiB and 12 MP).
4. On **PC B**, compare the full public-key fingerprint in the invitation against the original shown on PC A (after the IP:port). Abort if anything differs.
5. On **PC A**, click **Create code**. Enter the 8 digits directly on **PC B** and click **Pair PC**. Codes expire after 2 minutes, invalidate after the first successful pairing, lock after 3 failed attempts, and can be canceled anytime. Share the code separately from the invitation.
6. On **both PCs**, confirm the peer fingerprint under **Paired devices**. Use **Test connection** to check reachability. Revoke unknown entries immediately.

## Send Text & End Access

- To send from A to B, enable **Allow text receiving** for A on **PC B**. Both directions default to blocked on a new pairing. The grant stays active until revoked or re-paired.
- On **PC A**, enter up to 2,000 characters, choose B as recipient, and click **Send text**. Avoid personal data, passwords, or keys — the secret filter only catches common patterns.
- On **PC B**, the latest snippet appears at the bottom of the Devices window, where you can select or dismiss it. New snippets overwrite the previous one. Nox never executes incoming text, sends it to AI chat, or copies it to the clipboard.
- **Stop receiving** ends the session and clears the view, draft, and any open code (also triggered by closing the Devices window, switching offline, or activating Emergency Stop). Minimizing leaves the session active.
- **Revoke pairing** removes the peer on this PC. Remove it on the other PC too to clean up both lists. Already transmitted text cannot be recalled.

## Troubleshooting

Nox binds only the chosen private IPv4 address on TCP port `47681` and does not modify firewall rules. Guest networks, Wi-Fi client isolation, VPNs, or local network policies may block connections. Verify the selected addresses and status on both PCs first — do not disable security features. Re-pair after an IP or key-ID change.

If an interrupted pairing left an entry on one PC, revoke it before retrying. A missing send acknowledgment does not guarantee the snippet was not received; check the other screen before resending.

## Implementation & Limitations

- `Nox.Connect` implements `INoxDeviceSyncChannel`. The listener handles up to 4 concurrent connections (`SemaphoreSlim(4)`) with one typed message up to 16 KiB per TLS connection. It supports only pairing, ping/test, and text handoff — no file transfer, remote control, MCP calls, or background sync.
- Uses `SslStream` with TLS 1.2 or 1.3 and mutual certificates. The invitation pins the target address to the SHA-256 SPKI public-key fingerprint. Unknown identities are accepted only during an open pairing window for code verification, replacing a public CA chain with direct key pinning.
- The private device identity is created only on the first confirmed start inside the user's Windows CNG key store under `Nox.Connect.Device.v1` using a self-signed certificate; no root certificates are installed.
- `%LOCALAPPDATA%\Nox\data\devices.v1.bin` stores DPAPI-protected device IDs, addresses, ports, receive grants, and last-seen timestamps for up to 64 peers. Codes and message contents are never persisted to the device registry or permission log.
- QR rendering/reading uses `ZXing.Net 0.16.11` locally. The QR code holds only the public invitation (which still contains a local IP and reusable device ID — share only with the intended peer).
- Automated tests use isolated temporary identities over loopback. Physical two-PC LAN validation, varied network policy testing, and an independent security audit are still pending. Android, Wear OS, Bluetooth, auto-discovery, and project sync are future work.
