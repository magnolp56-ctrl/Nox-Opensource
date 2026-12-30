# Nox Connect · Windows-Vorschau

Mit Nox V8.0 kannst du einzelne Texte zwischen zwei Windows-PCs übergeben. Du brauchst auf beiden PCs dieselbe Vorschau, ein vertrauenswürdiges privates IPv4-Netz und direkten Zugriff auf beide Geräte. Es gibt keinen Cloud-Dienst für diese Funktion.

## Zwei PCs koppeln

1. Öffne auf **beiden PCs** in Nox **Einstellungen → Geräte → Nox Connect öffnen**. Alternativ gib `connect` in die Suche ein.
2. Wähle auf jedem PC seine eigene lokale IPv4-Adresse. Klicke jeweils auf **Empfang starten**. Wenn mehrere Adressen erscheinen, wähle das gemeinsame private Netz. Prüfe bei einer Sperre unter **Datenschutz** den Netzwerkmodus und den Notfall-Stopp.
3. Übertrage von **PC A** die komplette Einladung ab `NOX1` auf **PC B**. Du kannst auch **QR-Code anzeigen** wählen, nur den QR-Code als Bild übertragen und auf B **QR-Bild öffnen** wählen. Unterstützt werden PNG und JPEG bis 8 MiB und 12 Megapixel. Der Import füllt das Eingabefeld aus.
4. Vergleiche auf **PC B** die vollständige Schlüsselkennung in der Einladung mit dem Original auf A. Sie steht hinter der Adresse. Bei einer Abweichung brich ab.
5. Klicke auf **PC A** auf **Code erstellen**. Gib die acht Ziffern direkt auf **PC B** ein und wähle **PC koppeln**. Der Code gilt zwei Minuten, wird nach der ersten erfolgreichen Kopplung verworfen und nach drei Fehlversuchen gesperrt. Du kannst ihn jederzeit abbrechen. Teile ihn getrennt von der Einladung.
6. Prüfe auf **beiden PCs** die Kennung unter **Gekoppelte Geräte** gegen die Einladung des jeweils anderen PCs. Mit **Verbindung testen** kannst du prüfen, ob der andere PC antwortet. Unbekannte Einträge sofort widerrufen.

## Text übergeben und Zugriff beenden

- Für eine Übergabe von A nach B schaltest du auf **B** beim Eintrag für **A** den Textempfang ein. Bei der Kopplung sind beide Richtungen gesperrt. Die Freigabe gilt bis zum Entzug oder einer erneuten Kopplung.
- Gib auf **A** höchstens 2.000 Zeichen ein, wähle B als Empfänger und klicke auf **Text senden**. Vermeide persönliche Daten, Passwörter und Schlüssel. Der Filter erkennt nur einige typische Muster.
- Auf **B** erscheint der letzte Text unten im Gerätefenster. Er lässt sich markieren oder verwerfen. Ein neuer Text ersetzt den vorherigen. Nox führt den Inhalt nie als Befehl aus und übernimmt ihn weder in den Chat noch in die Zwischenablage.
- **Empfang stoppen** beendet die Sitzung und löscht die Anzeige, den Entwurf und einen offenen Code. Das geschieht auch beim Schließen des Gerätefensters, im Offline-Modus und beim Notfall-Stopp. Minimieren lässt die Sitzung aktiv.
- **Kopplung widerrufen** entfernt das Gerät auf diesem PC. Entferne den Eintrag auch am Gegenstück, wenn beide Listen bereinigt sein sollen. Bereits übertragene Informationen lassen sich nicht zurückrufen.

## Wenn die Verbindung ausbleibt

Nox bindet nur die gewählte IPv4-Adresse auf TCP-Port `47681`. Es ändert keine Firewall-Regeln. Gastnetze, voneinander isolierte WLAN-Clients, VPNs und lokale Netzwerkrichtlinien können die Verbindung verhindern. Prüfe zuerst die ausgewählten Adressen und den Status auf beiden PCs. Schalte keine Schutzfunktion ab. Bei geänderter Adresse oder Schlüsselkennung kopple die Geräte nach erneuter Prüfung neu.

Falls ein PC eine unterbrochene Kopplung bereits gespeichert hat, entferne den Eintrag vor dem nächsten Versuch. Eine fehlende Sendebestätigung schließt einen bereits erfolgten Empfang nicht aus. Prüfe vor dem Wiederholen den anderen Bildschirm.

## Implementierung und Grenzen

- `Nox.Connect` implementiert `INoxDeviceSyncChannel`. Der Dienst verarbeitet pro Verbindung eine typisierte Nachricht mit maximal 16 KiB. Der Gerätekanal unterstützt nur Kopplung, Verbindungstest und Textübergabe. Er enthält weder Dateizugriff noch Fernsteuerung, MCP-Aufrufe oder einen Hintergrundabgleich.
- Nox verwendet [SslStream](https://learn.microsoft.com/en-us/dotnet/core/extensions/sslstream-best-practices) mit TLS 1.2 oder 1.3 und beidseitigen Zertifikaten. Die Einladung bindet die Zieladresse an den SHA-256-Fingerabdruck des öffentlichen Schlüssels (SPKI). Neue Identitäten werden nur während eines offenen Kopplungsfensters zur Codeprüfung zugelassen. Hier ersetzt der direkte Schlüsselaustausch die Vertrauenskette einer öffentlichen Zertifizierungsstelle.
- Die private Geräteidentität entsteht erst beim ersten bestätigten Start im [Windows-CNG-Schlüsselspeicher](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.cngkey.create?view=net-10.0) des Benutzers unter `Nox.Connect.Device.v1`. Die Anwendung erzeugt dafür ein [selbstsigniertes Zertifikat](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.x509certificates.certificaterequest.createselfsigned?view=net-10.0) und installiert keine Stammzertifikate.
- `%LOCALAPPDATA%\Nox\data\devices.v1.bin` enthält per Windows DPAPI geschützte Gerätekennungen, Adressen, Ports, Freigaben und letzte Kontakte für höchstens 64 Geräte. Der private Schlüssel bleibt auch nach dem Widerruf eines Gegenstücks erhalten. Codes und Textinhalte landen weder in der Geräteliste noch im Berechtigungsprotokoll.
- Die QR-Verarbeitung verwendet [ZXing.Net 0.16.11](https://www.nuget.org/packages/ZXing.Net/0.16.11) lokal. Der QR-Code enthält nur die öffentliche Einladung. Auch diese enthält eine lokale Adresse und eine wiedererkennbare Gerätekennung. Teile sie nur mit dem vorgesehenen Gegenstück.
- Die automatisierten Netzwerktests verwenden getrennte temporäre Windows-Identitäten und Loopback. Die Abnahme zwischen zwei physischen PCs, die Prüfung der Netzwerkrichtlinien in verschiedenen Umgebungen und eine unabhängige Sicherheitsprüfung stehen aus. Android, Wear OS, Bluetooth, automatische Erkennung und die Synchronisierung ganzer Projekte gehören zu späteren Arbeitsschritten.
