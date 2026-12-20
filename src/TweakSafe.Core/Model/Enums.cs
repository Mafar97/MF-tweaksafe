namespace TweakSafe.Core.Model;

/// <summary>
/// How risky a tweak is. There is deliberately no "Advanced" level:
/// anything riskier than Moderate does not belong in TweakSafe.
/// </summary>
public enum RiskLevel
{
    /// <summary>Cosmetic or privacy setting that Windows itself exposes. Nothing breaks.</summary>
    Safe,
    /// <summary>Safe for the system, but turns off something a user might miss. Must explain why.</summary>
    Moderate,
}

/// <summary>What the user must do before a change is fully visible.</summary>
public enum RestartRequirement
{
    None = 0,
    Explorer = 1,
    SignOut = 2,
    Reboot = 3,
}

public enum RegHive
{
    CurrentUser,
    LocalMachine,
}

public enum RegValueKind
{
    DWord,
    QWord,
    String,
    ExpandString,
}

/// <summary>State of a tweak on this PC, read live from the registry.</summary>
public enum TweakState
{
    Off,
    On,
    /// <summary>Some of the tweak's values match, others do not.</summary>
    Partial,
    /// <summary>The tweak does not apply to this Windows version.</summary>
    Unsupported,
}
