using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Lore;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>Bir kararın bağlamının kopyası (motorun tamponları sonraki kararda değişir).</summary>
    internal sealed class GrowthContextSnapshot
    {
        /// <summary>Bağlam; yolu kopyadır.</summary>
        public GrowthQuery Query { get; }
        public string FirstChoice { get; }
        public GrowthStage Stage { get; }
        public string[] Path { get; }
        public string[] PathTags { get; }
        public List<string> Applied { get; } = new List<string>();
        public List<string> Relaxed { get; } = new List<string>();
        public int SiteLimitSkips { get; }

        public GrowthContextSnapshot(GrowthEngine engine)
        {
            GrowthQuery q = engine.LastQuery;
            var path = new List<IGrowthTemplate>(q.Path);
            Query = new GrowthQuery(q.DepthMeters, q.ParentTag, q.SocketType, q.SkeletonDistance, path, q.AreaId, q.Access, q.ParentAreaId,
                q.ParentAccess, q.Role, q.Floor, q.SectorRooms);
            FirstChoice = engine.LastFirstChoice;
            Stage = engine.LastStage;
            SiteLimitSkips = engine.LastSiteLimitSkips;
            Path = new string[Query.Path.Count];
            PathTags = new string[Query.Path.Count];
            for (int i = 0; i < Path.Length; i++)
            {
                Path[i] = Query.Path[i].Id;
                PathTags[i] = Query.Path[i].Tag;
            }

            foreach (LoreRule rule in engine.LastAppliedRules) Applied.Add(rule.Id);
            foreach (LoreRule rule in engine.LastRelaxedRules) Relaxed.Add(rule.Id);
        }
    }
}
