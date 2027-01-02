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
        // Takip: bu kadar geriden; Önde: bu aralıkta; Olay: bundan yakın (metre).
        private const float FollowRange = 24f, EventRange = 18f, ReplanEvery = 2f, TryLongerAfter = 0.5f, TryAnywhereAfter = 3f;
        private const int PathNodes = 64, GoalTries = 100;

        private readonly NavGraph graph;
        private readonly StalkerField field;
        private readonly StalkerSettings settings;
        private readonly StalkerBrain[] all;
        private readonly Func<ulong, bool> isSeen;
        private readonly ulong seed;
        private readonly NavSearch search;
        private readonly List<int> path = new List<int>(64);
        private ulong counter;
        private int from = -1, to = -1, goalNode = -1, pathIndex, failures, breaks;
        private float along, edgeLength, idle, stateLeft, farFor, replan, speed, placeWait;
        private bool mustReturn;
        private StalkerAreaData row;

        /// <param name="all">Bütün takipçiler (bu dahil): hedefler ayrık kalır, aynı anda yalnızca biri Takip'tedir.</param>
        public StalkerBrain(NavGraphBuilder nav, StalkerField field, StalkerSettings settings, ulong seed, Func<ulong, bool> isSeen, StalkerBrain[] all)
        {
            graph = nav.Graph;
            this.field = field;
            this.settings = settings;
            this.seed = WorldHash.Mix64(seed);
            this.isSeen = isSeen;
            this.all = all;
            search = new NavSearch(graph);
            search.Reserve(StalkerField.Capacity);
        }

        /// <summary>Dünyada mı? Sayıyı StalkerPack belirler.</summary>
        public bool IsActive { get; private set; }

        /// <summary>Son adımın hızı (m/sn).</summary>
        public float Speed { get; private set; }

        /// <summary>Gittiği düğüm; durduğunda -1.</summary>
        public int GoalNode => IsActive && IsPlaced && (search.State != NavSearchState.Idle || pathIndex < path.Count) ? goalNode : -1;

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

        public void SetActive(bool active)
        {
            IsActive = active;
            IsPlaced = false;
            IsPaused = true;
            HasChosen = false;
            mustReturn = false;
            breaks = field.Breaks;
            farFor = placeWait = Speed = 0f;
            NetDistance = float.PositiveInfinity;
            search.Cancel();
            path.Clear();
            pathIndex = 0;
        }

        public void Tick(float deltaTime, in StalkerView view)
        {
            IsPaused = true;
            HasChosen = false;
            Speed = 0f;
            row = view.Row;
            if (view.IsPaused || !field.IsReady) return;

            if (breaks != field.Breaks)
            {
                // Noclip, düşüş, ayak ya da ışınlanma bitti: eski yer artık kopuktur.
                breaks = field.Breaks;
                mustReturn = true;
                placeWait = 0f;
            }

            if (!IsPlaced || mustReturn)
            {
                NetDistance = IsPlaced ? DistanceTo(view) : float.PositiveInfinity;
                placeWait += deltaTime;
                IsPaused = !TryPlace(view.Position, mustReturn ? settings.ReturnRange : row.Placing);
                return;
            }

            IsPaused = false;
            NetDistance = DistanceTo(view);
            farFor = NetDistance > settings.FarRange ? farFor + deltaTime : 0f;
            placeWait = farFor > 0f ? placeWait + deltaTime : 0f;
            if ((farFor > settings.FarSeconds || float.IsInfinity(NetDistance)) && TryPlace(view.Position, row.Placing)) return;

            UpdateState(deltaTime, view);
            if (search.State == NavSearchState.Running) search.Step(PathNodes);
            if (search.State == NavSearchState.Found) TakePath();
            else if (search.State == NavSearchState.Failed)
            {
                // Yeni hedefe yol yok: durur, yeniden seçer (eski hedefi artık başkasının olabilir).
                search.Cancel();
                path.Clear();
                pathIndex = 0;
                idle = ++failures > 4 ? 2f : 0.1f;

                // Çıkmazda köşeye sıkıştı: oyuncunun içinden geçmez, görünmeden taşınır.
                if (State == StalkerState.Cekilme && failures > 2 && TryPlace(view.Position, row.Placing)) return;
            }

            if (pathIndex < path.Count)
            {
                // Arama sürerken durur: yeni yol bulunduğu kenardan başlar.
                if (search.State == NavSearchState.Idle) Walk(deltaTime);

                // Oyuncu yürürken hedef eskir: izleyen ve yaklaşan takipçi yolunu tazeler.
                if (State != StalkerState.Takip && State != StalkerState.Olay || (replan -= deltaTime) > 0f || search.State != NavSearchState.Idle || view.MustWait) return;
                ChooseGoal(view);
            }
            else if (search.State == NavSearchState.Idle && (idle -= deltaTime) <= 0f && !view.MustWait) ChooseGoal(view);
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

            if (NetDistance < row.Retreat)
            {
                // Çekilirken de yaklaşılıyorsa iki saniyede bir yeni yol aranır.
                if (State != StalkerState.Cekilme || stateLeft < 18f && field.DistanceTo(to) < field.DistanceTo(from)) Enter(StalkerState.Cekilme, 20f);
                return;
            }

            if (State == StalkerState.Cekilme)
            {
                if (NetDistance >= row.Placing.x || stateLeft <= 0f) ChooseState();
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
            Vector2 shares = row.Shares;
            float follow = IsFollowed() ? 0f : shares.y, pick = Unit() * (1f - shares.y + follow);
            if (pick < follow) Enter(StalkerState.Takip, Range(40f, 90f));
            else if (pick < follow + shares.x) Enter(StalkerState.Uzak, Range(20f, 50f));
            else Enter(StalkerState.Onde, Range(20f, 45f));
        }

        // Aynı anda en çok biri arkadan gelir.
        private bool IsFollowed()
        {
            foreach (StalkerBrain other in all) if (other != this && other.IsActive && other.State == StalkerState.Takip) return true;
            return false;
        }

        /// <summary>Öbür takipçilerin hedeflerinden (duruyorlarsa yerlerinden) yeterince uzak mı?</summary>
        internal bool IsGoalFree(int node)
        {
            float spacing = settings.GoalSpacing;
            Vector3 at = ToVector(graph.PositionOf(node));
            foreach (StalkerBrain other in all)
            {
                if (other == this || !other.IsActive || !other.IsPlaced) continue;
                int goal = other.GoalNode;
                if ((at - (goal >= 0 ? ToVector(graph.PositionOf(goal)) : other.Position)).sqrMagnitude < spacing * spacing) return false;
            }

            return true;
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
            float slow = row.Speed.x, fast = row.Speed.y;
            int goal = view.IsTraceDue && State != StalkerState.Cekilme && State != StalkerState.Olay ? Find(row.Retreat + 2f, 40f, view, false, true) : -1;
            idle = Range(0.3f, 0.8f);
            if (goal >= 0)
            {
                speed = Range(slow, Mathf.Lerp(slow, fast, 0.7f));
                Begin(goal, view);
                return;
            }

            switch (State)
            {
                case StalkerState.Uzak:
                    goal = Find(row.Placing.x, row.Placing.y, view, false);
                    speed = Range(slow, Mathf.Lerp(slow, fast, 0.3f));
                    break;
                case StalkerState.Takip:
                    goal = NetDistance <= FollowRange ? -1 : field.TrailNode(FollowRange, 18.0, this);
                    speed = Mathf.Lerp(slow, fast, (NetDistance - 20f) / 15f);
                    if (goal < 0 && NetDistance > 35f) goal = Find(18f, 35f, view, false);
                    break;
                case StalkerState.Onde:
                    goal = NetDistance >= 20f && NetDistance <= 40f && IsAhead(Position, view) ? -1 : Find(20f, 40f, view, true);
                    speed = Range(Mathf.Lerp(slow, fast, 0.5f), fast);
                    break;
                case StalkerState.Olay:
                    goal = NetDistance <= EventRange ? -1 : Find(row.Retreat + 1f, EventRange, view, false);
                    speed = fast;
                    break;
                default:
                    goal = Find(row.Placing.x, 90f, view, false);
                    if (goal < 0) goal = Find(NetDistance + 8f, 90f, view, false);
                    speed = fast;
                    break;
            }

            if (goal >= 0) Begin(goal, view);
            else if (State == StalkerState.Cekilme) failures++;
        }

        private void Begin(int goal, in StalkerView view)
        {
            // Çekilirken oyuncudan uzak uçtan başlanır; yol oyuncunun yanından geçmez.
            bool isRetreat = State == StalkerState.Cekilme;
            int start = isRetreat && field.DistanceTo(from) > field.DistanceTo(to) ? from : to;
            if (goal == start && along >= edgeLength) return;
            goalNode = goal;
            search.Begin(start, goal, 2f * StalkerField.Range, StalkerField.ToVec(view.Position), isRetreat ? Mathf.Clamp(NetDistance, 4f, row.Retreat - 2f) : row.Retreat);
            search.Step(PathNodes);
        }

        // Oyuncuya ağ uzaklığı [least, most] olan bir düğüm; arama rastgele bir yerden başlar.
        private int Find(float least, float most, in StalkerView view, bool mustBeAhead, bool mustBeSeen = false)
        {
            field.GetRange(least, most, out int start, out int count);
            if (count == 0) return -1;

            int first = (int)(Next() % (ulong)count);
            for (int i = 0; i < count && i < GoalTries; i++)
            {
                int node = field.NodeAt(start + (first + i) % count);
                if (graph.KindOf(node) == NavNodeKind.Door || !IsGoalFree(node)) continue;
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
            // Geride kaldıysa alanın en yüksek hızıyla yetişir.
            Speed = NetDistance > settings.HurryRange ? row.Speed.y : Mathf.Clamp(speed, row.Speed.x, row.Speed.y);
            float left = Speed * deltaTime;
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
            IsActive = true;
            breaks = field.Breaks;
            mustReturn = false;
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

        // Görünmeyen bir düğüme taşınır (ilk yerleşme de böyledir). Yer yoksa aralık önce biraz, sonra iyice genişler.
        private bool TryPlace(Vector3 player, Vector2 range)
        {
            if (placeWait > TryLongerAfter) range = new Vector2(Mathf.Max(row.Retreat + 5f, range.x - 7f), range.y + 5f);
            if (placeWait > TryAnywhereAfter) range = new Vector2(row.Retreat + 5f, settings.FarRange);
            field.GetRange(range.x, range.y, out int start, out int count);
            if (count == 0) return false;

            float apart = Mathf.Max(row.Retreat + 2f, range.x * 0.5f);
            int first = (int)(Next() % (ulong)count);
            for (int i = 0; i < count && i < GoalTries; i++)
            {
                int node = field.NodeAt(start + (first + i) % count);
                if (graph.KindOf(node) == NavNodeKind.Door || !IsGoalFree(node)) continue;

                Vector3 at = ToVector(graph.PositionOf(node));
                if ((at - player).sqrMagnitude <= apart * apart || isSeen(graph.CellOf(node))) continue;

                from = to = node;
                along = edgeLength = 0f;
                PassedDoor = -1;
                farFor = placeWait = 0f;
                mustReturn = false;
                IsPlaced = true;
                Relocations++;
                Position = at;
                NetDistance = (float)field.DistanceTo(node);
                ChooseState();
                return true;
            }

            return false;
        }

        public static Vector3 ToVector(in Vec3 v) => new Vector3((float)v.X, (float)v.Y, (float)v.Z);

        private float Range(float a, float b) => Mathf.Lerp(a, b, Unit());

        private float Unit() => (float)WorldHash.ToUnitDouble(Next());

        private ulong Next() => WorldHash.Mix64(seed + counter++);
    }
}
