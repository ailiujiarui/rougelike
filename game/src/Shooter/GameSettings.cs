using Godot;

namespace TriangleBrawl.Game.Shooter;

public enum EffectDensityLevel { Low, Medium, High }

public sealed class GameSettings
{
    private const string DefaultPath = "user://settings.cfg";
    private readonly string _path;
    public bool ReducedEffects { get; private set; }
    public EffectDensityLevel EffectDensity { get; private set; } = EffectDensityLevel.Medium;

    public event Action? Changed;

    private GameSettings(string path) => _path = path;

    public static GameSettings Load(string path = DefaultPath)
    {
        var settings = new GameSettings(path);
        try
        {
            var config = new ConfigFile();
            if (config.Load(path) != Error.Ok) return settings;
            var reducedValue = config.GetValue("effects", "reduced", false);
            var densityValue = config.GetValue("effects", "density", "medium");
            if (reducedValue.VariantType != Variant.Type.Bool || densityValue.VariantType != Variant.Type.String)
                return settings;
            settings.ReducedEffects = reducedValue.AsBool();
            var density = densityValue.AsString();
            settings.EffectDensity = density switch
            {
                "low" => EffectDensityLevel.Low,
                "high" => EffectDensityLevel.High,
                _ => EffectDensityLevel.Medium,
            };
        }
        catch
        {
            return new GameSettings(path);
        }
        return settings;
    }

    public void SetReducedEffects(bool value)
    {
        if (ReducedEffects == value) return;
        ReducedEffects = value;
        SaveAndNotify();
    }

    public void SetEffectDensity(EffectDensityLevel value)
    {
        if (EffectDensity == value) return;
        EffectDensity = value;
        SaveAndNotify();
    }

    private void SaveAndNotify()
    {
        var config = new ConfigFile();
        config.SetValue("effects", "reduced", ReducedEffects);
        config.SetValue("effects", "density", EffectDensity.ToString().ToLowerInvariant());
        config.Save(_path);
        Changed?.Invoke();
    }
}
