using System;
using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Soket türleri. Varsayılan katalog beş türü bilir: door, vent, hatch, window, open. Register ile veriden
    /// yeni tür eklenir. Kayıtlar yalnızca eklenir; okuma thread-safe'tir (kilitli).
    /// </summary>
    public sealed class SocketTypeCatalog
    {
        public const string Door = "door";
        public const string Vent = "vent";
        public const string Hatch = "hatch";
        public const string Window = "window";
        public const string Open = "open";

        private readonly Dictionary<string, SocketTypeDefinition> types = new Dictionary<string, SocketTypeDefinition>();
        private readonly object gate = new object();

        /// <summary>Varsayılan ölçüler (kapı model standardı): kapı 1.8 × 2.4 m, vent 1 × 1 m, kapak 1 × 1 m, pencere 2 × 1.2 m.</summary>
        public static SocketTypeCatalog Default { get; } = CreateDefault();

        public void Register(SocketTypeDefinition type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));

            lock (gate)
            {
                if (types.ContainsKey(type.Id)) throw new ArgumentException($"Soket türü zaten kayıtlı: {type.Id}", nameof(type));
                types.Add(type.Id, type);
            }
        }

        public bool TryGet(string id, out SocketTypeDefinition type)
        {
            lock (gate) return types.TryGetValue(id ?? string.Empty, out type);
        }

        public SocketTypeDefinition Get(string id)
        {
            if (TryGet(id, out SocketTypeDefinition type)) return type;
            throw new KeyNotFoundException($"Bilinmeyen soket türü: {id}");
        }

        /// <summary>Kenar durumunun varsayılan soket türü (prosedürel hücrelerin portalları için).</summary>
        public static string TypeOf(EdgeState state)
        {
            switch (state)
            {
                case EdgeState.Door: return Door;
                case EdgeState.Window: return Window;
                default: return Open;
            }
        }

        private static SocketTypeCatalog CreateDefault()
        {
            var catalog = new SocketTypeCatalog();
            catalog.Register(new SocketTypeDefinition(Door, true, false, true, false, 180, 240, EdgeState.Door, CoverStyle.SlidingPair));
            catalog.Register(new SocketTypeDefinition(Vent, true, false, true, false, 100, 100, EdgeState.Door));
            catalog.Register(new SocketTypeDefinition(Hatch, true, false, true, true, 100, 100, EdgeState.Door));
            catalog.Register(new SocketTypeDefinition(Window, false, true, false, false, 200, 120, EdgeState.Window));
            catalog.Register(new SocketTypeDefinition(Open, true, true, false, false, 400, 300, EdgeState.Open));
            return catalog;
        }
    }
}
