# Nox Installer (Vorbereitet — Phase 10)

Status: **Vorbereitet** (Architektur dokumentiert, Paketierung und Signierung folgen in Phase 10).

Geplante Zielartefakte:
- `Nox.Setup.exe` oder benutzerbezogenes MSIX-Paket (kein Admin-Zwang für Basisinstallation)
- `Nox.exe` (Native WinUI 3 Anwendung)
- `Nox.Recovery.exe` (Unabhängiges Recovery-Werkzeug ohne WinUI-3-Abhängigkeit)
- SHA-256-Prüfsummendatei (`SHA256SUMS.txt`)
- Vollständige Deinstallation inkl. optionaler Bereinigung von `%LocalAppData%\Nox`

Signaturhinweis:
- Für öffentliche Distribution wird ein gültiges Code-Signing-Zertifikat (z. B. EV/OV Code Signing oder Azure Trusted Signing) benötigt.
- Es werden keine erfundenen, selbst-signierten oder ungeprüften Produktionssignaturen eingebettet.
