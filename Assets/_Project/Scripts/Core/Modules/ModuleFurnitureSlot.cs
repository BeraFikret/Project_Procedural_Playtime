using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Modules
{
    /// <summary>Modülde adlı mobilya yuvası: yerel kutu (1/16 m, pivottan). Ad, model eşleme tablosunun anahtarıdır.</summary>
    public readonly struct ModuleFurnitureSlot
    {
        public string Name { get; }
        public GridBox Box { get; }

        public ModuleFurnitureSlot(string name, in GridBox box)
        {
            Name = name ?? string.Empty;
            Box = box;
        }

        public override string ToString() => $"{Name} {Box}";
    }
}
