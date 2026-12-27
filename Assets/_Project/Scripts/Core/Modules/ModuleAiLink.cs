namespace ProjectProceduralPlaytime.Core.Modules
{
    /// <summary>İki yapay zekâ düğümü arasındaki bağ (düğüm sıraları; iki yönlü).</summary>
    public readonly struct ModuleAiLink
    {
        public int From { get; }
        public int To { get; }

        public ModuleAiLink(int from, int to)
        {
            From = from;
            To = to;
        }

        public override string ToString() => $"{From}-{To}";
    }
}
