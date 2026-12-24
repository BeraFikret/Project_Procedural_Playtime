using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Sites;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public sealed class SiteTreeTests
    {
        private const int Range = 30;

        [TestCase(12345)]
        [TestCase(-7)]
        public void EveryParentChain_ReachesTheRoot_InExactlyTierSteps(int seed)
        {
            foreach (SiteCoord start in SiteTestKit.Square(Range))
            {
                SiteCoord current = start;
                var seen = new HashSet<SiteCoord> { current };
                int steps = 0;
                while (SiteTree.TryGetParent(seed, current, out SiteDirection direction))
                {
                    SiteCoord parent = current.Step(direction);
                    Assert.That(parent.Tier, Is.EqualTo(current.Tier - 1), $"{current}: ebeveyn köke bir adım yakın olmalı");
                    Assert.That(seen.Add(parent), $"{start}: döngü");
                    current = parent;
                    steps++;
                }

                Assert.That(current.IsRoot, $"{start}: zincir kökte bitmeli");
                Assert.That(steps, Is.EqualTo(start.Tier));
            }
        }

        [Test]
        public void ParentDecision_DependsOnlyOnSeedAndCell()
        {
            // İki farklı sırayla sorulunca aynı; komşulara ya da önceki sorulara bağlı değil.
            var forward = new Dictionary<SiteCoord, SiteDirection>();
            foreach (SiteCoord c in SiteTestKit.Square(Range))
            {
                if (SiteTree.TryGetParent(SiteTestKit.Seed, c, out SiteDirection d)) forward[c] = d;
            }

            var coords = new List<SiteCoord>(SiteTestKit.Square(Range));
            coords.Reverse();
            int changedWithSeed = 0, twoCandidates = 0;
            foreach (SiteCoord c in coords)
            {
                bool has = SiteTree.TryGetParent(SiteTestKit.Seed, c, out SiteDirection d);
                Assert.That(has, Is.EqualTo(!c.IsRoot));
                if (!has) continue;

                Assert.That(d, Is.EqualTo(forward[c]));
                if (c.X != 0 && c.Z != 0)
                {
                    twoCandidates++;
                    SiteTree.TryGetParent(SiteTestKit.Seed + 1, c, out SiteDirection other);
                    if (other != d) changedWithSeed++;
                }
                else
                {
                    // Tek aday: seed fark etmez.
                    SiteTree.TryGetParent(SiteTestKit.Seed + 1, c, out SiteDirection other);
                    Assert.That(other, Is.EqualTo(d));
                }
            }

            TestContext.WriteLine($"İki adaylı {twoCandidates} hücrenin {changedWithSeed} tanesinde seed+1 başka ebeveyn seçti");
            Assert.That(changedWithSeed, Is.InRange(twoCandidates * 4 / 10, twoCandidates * 6 / 10));
        }

        [Test]
        public void ExtraLinks_AreSymmetric_AndHaveTheExpectedRate()
        {
            WorldSettings settings = WorldSettings.Default;
            int candidates = 0, extra = 0, treeEdges = 0;
            foreach (SiteCoord c in SiteTestKit.Square(Range))
            {
                foreach (SiteDirection d in new[] { SiteDirection.East, SiteDirection.North })
                {
                    SiteCoord n = c.Step(d);
                    SiteDirection back = SiteMath.Opposite(d);
                    Assert.That(SiteTree.RollsExtraLink(SiteTestKit.Seed, settings, n, back),
                        Is.EqualTo(SiteTree.RollsExtraLink(SiteTestKit.Seed, settings, c, d)), "iki uçtan aynı karar");
                    Assert.That(SiteTree.IsTreeEdge(SiteTestKit.Seed, n, back), Is.EqualTo(SiteTree.IsTreeEdge(SiteTestKit.Seed, c, d)));
                    Assert.That(SiteTree.HasLink(SiteTestKit.Seed, settings, n, back),
                        Is.EqualTo(SiteTree.HasLink(SiteTestKit.Seed, settings, c, d)));

                    if (SiteTree.IsTreeEdge(SiteTestKit.Seed, c, d))
                    {
                        treeEdges++;
                        Assert.That(SiteTree.HasLink(SiteTestKit.Seed, settings, c, d), "ağaç kenarı her zaman vardır");
                        continue;
                    }

                    candidates++;
                    if (SiteTree.RollsExtraLink(SiteTestKit.Seed, settings, c, d)) extra++;
                }
            }

            double rate = extra / (double)candidates;
            TestContext.WriteLine($"Ağaç kenarı {treeEdges}, ağaç dışı kenar {candidates}, ek bağlantı {extra} (%{100 * rate:F1})");
            Assert.That(rate, Is.InRange(0.13, 0.17));
            Assert.That(new WorldSettings(extraLinkProbability: 0.0).ExtraLinkProbability, Is.Zero);
            Assert.That(SiteTree.RollsExtraLink(SiteTestKit.Seed, new WorldSettings(extraLinkProbability: 0.0), new SiteCoord(3, 4), SiteDirection.East), Is.False);
        }
    }
}
