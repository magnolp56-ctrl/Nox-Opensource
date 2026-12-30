namespace Nox.Core;

public sealed record WinKeyEvaluation(bool ShouldToggleStartMenu, bool ShouldMaskWindowsStartMenu);

/// <summary>
/// Reine, unit-testbare Zustandsmaschine für die physische Windows-Taste (Solo-Tap vs. Chord).
/// Speichert keinerlei Zeichen-Eingaben, bricht niemals Win+L / Win+E / Win+Shift+S ab,
/// und reagiert ausschließlich wenn Nox aktiv im Vordergrund ist und Gaming-Mode aus ist.
/// </summary>
public sealed class WinKeyTapStateMachine
{
    private bool _winDown;
    private bool _chordUsed;
    private bool _eligibleOnDown;

    public bool IsWinHeld => _winDown;

    public void Reset()
    {
        _winDown = false;
        _chordUsed = false;
        _eligibleOnDown = false;
    }

    public void OnWinKeyDown(bool featureEnabled, bool isNoxForegroundOrStartOpen, bool isGamingModeActive)
    {
        if (_winDown)
        {
            // Auto-Repeat ignorieren, damit langes Halten nicht mehrfach triggert.
            return;
        }

        _winDown = true;
        _chordUsed = false;
        _eligibleOnDown = featureEnabled && isNoxForegroundOrStartOpen && !isGamingModeActive;
    }

    public void OnOtherKeyActivity()
    {
        if (_winDown)
        {
            // Sobald eine beliebige weitere Taste gedrückt wird (z. B. L in Win+L),
            // darf Nox den Druck niemals maskieren oder das Startmenü öffnen.
            _chordUsed = true;
        }
    }

    public WinKeyEvaluation OnWinKeyUp(bool featureEnabled, bool isNoxForegroundOrStartOpen, bool isGamingModeActive)
    {
        bool shouldTrigger = _winDown
            && !_chordUsed
            && _eligibleOnDown
            && featureEnabled
            && isNoxForegroundOrStartOpen
            && !isGamingModeActive;

        Reset();
        return shouldTrigger
            ? new WinKeyEvaluation(ShouldToggleStartMenu: true, ShouldMaskWindowsStartMenu: true)
            : new WinKeyEvaluation(ShouldToggleStartMenu: false, ShouldMaskWindowsStartMenu: false);
    }
}
