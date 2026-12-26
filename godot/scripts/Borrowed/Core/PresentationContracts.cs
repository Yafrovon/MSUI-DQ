// Borrowed from SuperUI-ARPG: src/Arpg.Core/PresentationContracts.cs (FPS-LAW PIPE-02). Local edits are allowed here and only here.
namespace Arpg.Core;

// Small engine-independent presentation contracts adapted from SuperUI-War.
// They describe appearance and effects without importing its turn-based rules.
public sealed record AppearanceReference
{
    public string? Race { get; init; }
    public string? Sex { get; init; }
    public int? SkinId { get; init; }
    public int? FaceId { get; init; }
    public int? HairStyleId { get; init; }
    public int? HairColorId { get; init; }
    public int? FacialHairId { get; init; }
}
public sealed record SpellPresentationVariant
{
    public int SourceSpellId { get; init; }
    public IReadOnlyDictionary<string,int> PhaseSources { get; init; } = new Dictionary<string,int>();
    public IReadOnlyList<SpellEmitterRecipe> Emitters { get; init; } = [];
}
public sealed record SpellEmitterRecipe
{
    public string Phase { get; init; } = "impact";
    public int? EmitterIndex { get; init; }
    public string BirthColor { get; init; } = "#ffffff";
    public string MidColor { get; init; } = "#ffa044";
    public string DeathColor { get; init; } = "#663311";
    public double Intensity { get; init; } = 1;
    public double EmissionRateMultiplier { get; init; } = 1;
    public double SizeMultiplier { get; init; } = 1;
    public double LifetimeMultiplier { get; init; } = 1;
    public double SpeedMultiplier { get; init; } = 1;
}
