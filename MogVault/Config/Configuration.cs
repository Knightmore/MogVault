using Dalamud.Configuration;

namespace MogVault.Config;

public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    public string? Language { get; set; }

    public int StaleDays { get; set; } = 7;

    public int ForgetFreeCompanyDays { get; set; }

    public Dictionary<ulong, string> IgnoredFreeCompanies { get; set; } = [];

    public bool Backups { get; set; } = true;

    public int BackupDays { get; set; } = 7;

    public bool HideNames { get; set; }

    public bool HideTooltipNames { get; set; }

    public bool ItemTooltips { get; set; }

    public bool TooltipOnlyCurrent { get; set; }

    public bool TooltipMarket { get; set; } = true;

    public System.Numerics.Vector4? TooltipColor { get; set; }

    public List<uint> CurrencyColumns { get; set; } = [];

    public ulong NameSeed { get; set; }
}

