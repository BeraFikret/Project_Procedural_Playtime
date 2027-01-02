using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Nav;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Takipçinin aklı (DESIGN.md bölüm 24): yol ağının kenarlarında yürüyen görünmez bir nokta. Ağa ve kayda yazmaz;
    /// rastgeleliği tohum + sayaçtandır. Aramalar karelere bölünür, dururken bellek ayrılmaz.
    /// </summary>
    internal sealed class StalkerBrain
    {
        public const float SlowSpeed = 1.6f, FastSpeed = 3.5f, RetreatRange = 12f, RelocateRange = 40f;
        private const float FieldRange = 130f, FarRange = 110f, FarSeconds = 4f, FieldEvery = 0.25f, ReplanEvery = 2f, Jump = 5f;
        private const int FieldNodes = 48, PathNodes = 64, GoalTries = 100, TrailSize = 256;

        private readonly NavGraphBuilder nav;
        private readonly NavGraph graph;
        private readonly Func<ulong, bool> isSeen;
        private readonly ulong seed;
        private readonly NavSearch search;
        private readonly List<int> path = new List<int>(64);
        private readonly int[] trail = new int[TrailSize];
        private readonly double[] trailAt = new double[TrailSize];
        private NavSearch field, nextField;
        private ulong counter;
        private int from = -1, to = -1, pathIndex, trailCount, failures;
        private float along, edgeLength, idle, stateLeft, farFor, fieldWait, replan, speed;
        private double walked;
        private Vector3 lastPlayer;
        private bool hasPlayer;

        public StalkerBrain(NavGraphBuilder nav, int worldSeed, Func<ulong, bool> isSeen)
        {
            this.nav = nav;
            this.isSeen = isSeen;
            graph = nav.Graph;
            seed = WorldHash.Mix64((ulong)(uint)worldSeed ^ 0x54414B4950UL);
            search = new NavSearch(graph);
            field = new NavSearch(graph);
            nextField = new NavSearch(graph);
        }

        public StalkerState State { get; private set; } = StalkerState.Uzak;
        public bool IsPlaced { get; private set; }
        public bool IsPaused { get; private set; }
        public Vector3 Position { get; private set; }

        /// <summary>Bu karede hedef seçti (ağır iş): aynı karede iz bırakılmaz.</summary>
        public bool HasChosen { get; private set; }

        /// <summary>Yürüdüğü yön (yatay, birim).</summary>
        public Vector3 Heading { get; private set; } = Vector3.forward;

        /// <summary>Oyuncuya ağ üzerinden uzaklık; yol yoksa sonsuz.</summary>
        public float NetDistance { get; private set; } = float.PositiveInfinity;

        /// <summary>Bulunduğu hücre.</summary>
        public ulong Cell => IsPlaced ? graph.CellOf(along * 2f <= edgeLength ? from : to) : 0UL;

        /// <summary>En son geçtiği kapı eşiği (-1: yok) ve ondan beri yürüdüğü yol.</summary>
        public int PassedDoor { get; private set; } = -1;
        public float SinceDoor { get; private set; }

        /// <summary>Görünmeden taşınma sayısı (ilk yerleşme dahil).</summary>
        public int Relocations { get; private set; }

        /// <summary>Kalan yol (hata ayıklama çizgisi).</summary>
        public IReadOnlyList<int> Path => path;
        public int PathIndex => pathIndex;
        public int FromNode => from;
        public int ToNode => to;

        public void Tick(float deltaTime, in StalkerView view)
        {
            IsPaused = true;
            HasChosen = false;
            if (view.IsPaused)
            {
                hasPlayer = false;
                return;
            }

            int player = graph.Nearest(view.Cell, ToVec(view.Position));
            if (player < 0) return;

            Record(player, view.Position);
            UpdateField(player, deltaTime);
            if (field.State != NavSearchState.Found) return;

            if (!IsPlaced)
            {
                NetDistance = float.PositiveInfinity;
                IsPaused = !TryPlace(view.Position);
                return;
            }

            IsPaused = false;
            NetDistance = DistanceTo(view);
            farFor = NetDistance > FarRange ? farFor + deltaTime : 0f;
            if (farFor > FarSeconds && TryPlace(view.Position)) return;

            UpdateState(deltaTime, view);
            if (search.State == NavSearchState.Running) search.Step(PathNodes);
            if (search.State == NavSearchState.Found) TakePath();
            else if (search.State == NavSearchState.Failed)
            {
                search.Cancel();
                idle = ++failures > 4 ? 2f : 0.1f;
            }

            if (pathIndex < path.Count)
            {
                // Arama sürerken durur: yeni yol bulunduğu kenardan başlar.
                if (search.State == NavSearchState.Idle) Walk(deltaTime);

                // Oyuncu yürürken hedef eskir: izleyen ve yaklaşan takipçi yolunu tazeler.
                if (State != StalkerState.Takip && State != StalkerState.Olay || (replan -= deltaTime) > 0f || search.State != NavSearchState.Idle) return;
                ChooseGoal(view);
            }
            else if (search.State == NavSearchState.Idle && (idle -= deltaTime) <= 0f) ChooseGoal(view);
        }

        // Oyuncunun geçtiği düğümler ve o ana kadar yürüdüğü yol.
        private void Record(int node, Vector3 at)
        {
            float moved = hasPlayer ? Vector3.Distance(at, lastPlayer) : 0f;
            if (!hasPlayer || moved > Jump)
            {
                trailCount = 0;
                walked = 0.0;
                moved = 0f;
            }

            hasPlayer = true;
            lastPlayer = at;
            walked += moved;
            if (trailCount > 0 && trail[(trailCount - 1) % TrailSize] == node) return;

            trail[trailCount % TrailSize] = node;
            trailAt[trailCount % TrailSize] = walked;
            trailCount++;
        }

        private void UpdateField(int player, float deltaTime)
        {
            fieldWait -= deltaTime;
            if (nextField.State == NavSearchState.Running) nextField.Step(FieldNodes);
            else if (fieldWait <= 0f && (field.State != NavSearchState.Found || field.Start != player || field.GraphVersion != graph.Version))
            {
                nextField.Begin(player, -1, FieldRange);
                nextField.Step(FieldNodes);
                fieldWait = FieldEvery;
            }

            if (nextField.State != NavSearchState.Found) return;
            (field, nextField) = (nextField, field);
            nextField.Cancel();
        }

        private float DistanceTo(in StalkerView view)
        {
            // Aynı hücrede duvar yoktur: düz uzaklık.
            if (graph.CellOf(from) == view.Cell && graph.CellOf(to) == view.Cell) return Vector3.Distance(Position, view.Position);
            return (float)Math.Min(field.DistanceTo(from) + along, field.DistanceTo(to) + edgeLength - along);
        }

        private void UpdateState(float deltaTime, in StalkerView view)
        {
            stateLeft -= deltaTime;
            if (State == StalkerState.Olay && !view.IsEvent)
            {
                Enter(StalkerState.Cekilme, 20f);
                return;
            }

            if (NetDistance < RetreatRange)
            {
                // Çekilirken de yaklaşılıyorsa iki saniyede bir yeni yol aranır.
                if (State != StalkerState.Cekilme || stateLeft < 18f && field.DistanceTo(to) < field.DistanceTo(from)) Enter(StalkerState.Cekilme, 20f);
                return;
            }

            if (State == StalkerState.Cekilme)
            {
                if (NetDistance >= RelocateRange || stateLeft <= 0f) ChooseState();
                return;
            }

            if (view.IsEvent)
            {
                if (State != StalkerState.Olay) Enter(StalkerState.Olay, 0f);
                return;
            }

            // İz zamanı: uzakta gezinmek yerine görünen bir yere gelir.
            if (view.IsTraceDue && State == StalkerState.Uzak) Enter(StalkerState.Onde, Range(20f, 45f));
            if (stateLeft > 0f) return;
            ChooseState();
        }

        private void ChooseState()
        {
            float pick = Unit();
            if (pick < 0.3f) Enter(StalkerState.Uzak, Range(20f, 50f));
            else if (pick < 0.75f) Enter(StalkerState.Takip, Range(40f, 90f));
            else Enter(StalkerState.Onde, Range(20f, 45f));
        }

        private void Enter(StalkerState state, float seconds)
        {
            State = state;
            stateLeft = seconds;
            idle = 0f;
            failures = 0;
            search.Cancel();

            // Kenarın ortasında durabilir; yeni yol iki uçtan birinden başlar.
            path.Clear();
            pathIndex = 0;
        }

        private void ChooseGoal(in StalkerView view)
        {
            HasChosen = true;
            replan = ReplanEvery;
            int goal = view.IsTraceDue && State != StalkerState.Cekilme && State != StalkerState.Olay ? Find(RetreatRange + 2f, 40f, view, false, true) : -1;
            idle = Range(0.3f, 0.8f);
            if (goal >= 0)
            {
                speed = Range(2f, 3f);
                Begin(goal, view);
                return;
            }

            switch (State)
            {
                case StalkerState.Uzak:
                    goal = Find(40f, 80f, view, false);
                    speed = Range(SlowSpeed, 2.2f);
                    break;
                case StalkerState.Takip:
                    goal = NetDistance <= 24f ? -1 : TrailNode();
                    speed = Mathf.Lerp(SlowSpeed, FastSpeed, (NetDistance - 20f) / 15f);
                    if (goal < 0 && NetDistance > 35f) goal = Find(18f, 35f, view, false);
                    break;
                case StalkerState.Onde:
                    goal = NetDistance >= 20f && NetDistance <= 40f && IsAhead(Position, view) ? -1 : Find(20f, 40f, view, true);
                    speed = Range(2.5f, FastSpeed);
                    break;
                case StalkerState.Olay:
                    goal = NetDistance <= 18f ? -1 : Find(13f, 18f, view, false);
                    speed = FastSpeed;
                    break;
                default:
                    goal = Find(RelocateRange, 90f, view, false);
                    if (goal < 0) goal = Find(NetDistance + 8f, 90f, view, false);
                    speed = FastSpeed;
                    break;
            }

            if (goal >= 0) Begin(goal, view);
        }

        private void Begin(int goal, in StalkerView view)
        {
            // Çekilirken oyuncudan uzak uçtan başlanır; yol oyuncunun yanından geçmez.
            bool isRetreat = State == StalkerState.Cekilme;
            int start = isRetreat && field.DistanceTo(from) > field.DistanceTo(to) ? from : to;
            if (goal == start && along >= edgeLength) return;
            search.Begin(start, goal, 2f * FieldRange, ToVec(view.Position), isRetreat ? Mathf.Clamp(NetDistance, 4f, 10f) : RetreatRange);
            search.Step(PathNodes);
        }

        // Oyuncuya ağ uzaklığı [least, most] olan bir düğüm; arama rastgele bir yerden başlar.
        private int Find(float least, float most, in StalkerView view, bool mustBeAhead, bool mustBeSeen = false)
        {
            int count = field.SettledCount;
            if (count == 0) return -1;

            int first = (int)(Next() % (ulong)count);
            for (int i = 0; i < count && i < GoalTries; i++)
            {
                int node = field.SettledAt((first + i * 7) % count);
                double distance = field.DistanceTo(node);
                if (distance < least || distance > most || graph.KindOf(node) == NavNodeKind.Door) continue;
                if (mustBeAhead && !IsAhead(ToVector(graph.PositionOf(node)), view) || mustBeSeen && !isSeen(graph.CellOf(node))) continue;
                return node;
            }

            return -1;
        }

        private static bool IsAhead(Vector3 at, in StalkerView view)
        {
            Vector3 way = at - view.Position, forward = view.Forward;
            way.y = forward.y = 0f;
            return Vector3.Dot(way.normalized, forward.normalized) > 0.6f;
        }

        // Oyuncunun yaklaşık 24 m önce geçtiği düğüm.
        private int TrailNode()
        {
            for (int i = trailCount - 1; i >= 0 && i > trailCount - TrailSize; i--)
            {
                int node = trail[i % TrailSize];
                if (walked - trailAt[i % TrailSize] >= 24.0 && field.DistanceTo(node) >= 18.0) return node;
            }

            return -1;
        }

        private void TakePath()
        {
            search.GetPath(path);
            search.Cancel();
            failures = 0;
            pathIndex = 0;
            if (path[0] == to) return;

            // Geri dönüş: kenar ters çevrilir.
            (from, to) = (to, from);
            along = edgeLength - along;
        }

        private void Walk(float deltaTime)
        {
            float left = Mathf.Clamp(speed, SlowSpeed, FastSpeed) * deltaTime;
            SinceDoor += left;
            while (true)
            {
                float rest = edgeLength - along;
                if (left < rest)
                {
                    along += left;
                    break;
                }

                left -= rest;
                along = edgeLength;
                if (graph.KindOf(to) == NavNodeKind.Door)
                {
                    PassedDoor = to;
                    SinceDoor = left;
                }

                if (++pathIndex >= path.Count)
                {
                    idle = State == StalkerState.Uzak ? Range(2f, 6f) : 0.5f;
                    break;
                }

                from = to;
                to = path[pathIndex];
                along = 0f;
                edgeLength = Vector3.Distance(ToVector(graph.PositionOf(from)), ToVector(graph.PositionOf(to)));
            }

            Place();
        }

        private void Place()
        {
            Vector3 a = ToVector(graph.PositionOf(from)), b = ToVector(graph.PositionOf(to)), way = b - a;
            Position = edgeLength > 0f ? Vector3.Lerp(a, b, along / edgeLength) : b;
            way.y = 0f;
            if (way.sqrMagnitude > 1e-4f) Heading = way.normalized;
        }

        /// <summary>Belli bir düğüme koyar (testler).</summary>
        internal void PlaceAt(int node)
        {
            from = to = node;
            along = edgeLength = 0f;
            IsPlaced = true;
            IsPaused = false;
            Enter(StalkerState.Uzak, 30f);
            Place();
        }

        /// <summary>Kapıdan geçmiş ve since metre yürümüş gibi (testler).</summary>
        internal void PassThrough(int doorNode, float since)
        {
            PassedDoor = doorNode;
            SinceDoor = since;
        }

        // Görünmeyen ve 40 m'den uzak bir düğüme taşınır (ilk yerleşme de böyledir).
        private bool TryPlace(Vector3 player)
        {
            int count = field.SettledCount;
            if (count == 0) return false;

            int first = (int)(Next() % (ulong)count);
            for (int i = 0; i < count && i < GoalTries; i++)
            {
                int node = field.SettledAt((first + i) % count);
                double distance = field.DistanceTo(node);
                if (distance < RelocateRange + 2f || distance > 90.0 || graph.KindOf(node) == NavNodeKind.Door) continue;

                Vector3 at = ToVector(graph.PositionOf(node));
                if ((at - player).sqrMagnitude <= RelocateRange * RelocateRange || isSeen(graph.CellOf(node))) continue;

                from = to = node;
                along = edgeLength = 0f;
                PassedDoor = -1;
                farFor = 0f;
                IsPlaced = true;
                Relocations++;
                Position = at;
                NetDistance = (float)distance;
                Enter(StalkerState.Uzak, Range(10f, 30f));
                return true;
            }

            return false;
        }

        public static Vector3 ToVector(in Vec3 v) => new Vector3((float)v.X, (float)v.Y, (float)v.Z);

        private static Vec3 ToVec(Vector3 v) => new Vec3(v.x, v.y, v.z);

        private float Range(float a, float b) => Mathf.Lerp(a, b, Unit());

        private float Unit() => (float)WorldHash.ToUnitDouble(Next());

        private ulong Next() => WorldHash.Mix64(seed + counter++);
    }
}
