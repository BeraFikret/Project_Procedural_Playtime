namespace ProjectProceduralPlaytime.Core.Modules
{
    /// <summary>Modülün yapay zekâ düğümü: ad, tür (ör. "patrol", "hide") ve yerel konum (1/16 m, pivottan).</summary>
    public readonly struct ModuleAiNode
    {
        public string Name { get; }
        public string Kind { get; }
        public int X { get; }
        public int Y { get; }
        public int Z { get; }

        public ModuleAiNode(string name, string kind, int x, int y, int z)
        {
            Name = name ?? string.Empty;
            Kind = kind ?? string.Empty;
            X = x;
            Y = y;
            Z = z;
        }

        public override string ToString() => $"{Name} ({Kind}) {X},{Y},{Z}";
    }
}
