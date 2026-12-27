using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using ProjectProceduralPlaytime.Core.Sites.Layers;

namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// Dünyanın katman listesi. SiteGenerator yalnızca bunu çalıştırır; hiçbir katmanı adıyla bilmez. Katmanlar
    /// Order'a (eşitlikte Id'ye) göre sıralanır; Id'ler tektir. Değişmez.
    /// </summary>
    public sealed class WorldDefinition
    {
        private readonly ISiteLayer[] layers;
        private readonly ReadOnlyCollection<ISiteLayer> view;

        /// <summary>
        /// Dünyanın iskeleti (M8): şaft, trunk'lar (yan kapılarıyla), spawn kompleksi ve şaftın sahanlık kapıları.
        /// Gerisi kapılar açıldıkça büyür.
        /// </summary>
        public static WorldDefinition Default { get; } = new WorldDefinition(new ISiteLayer[]
        {
            new ShaftLayer(), new TrunkLayer(), new SpawnLayer(), new LandingLayer(),
        });

        /// <summary>Eski iskelet (şaft ve trunk ağacı); Default ile aynı nesne. Eski testler bunu kullanır.</summary>
        public static WorldDefinition ShaftSites => Default;

        /// <summary>
        /// Tesis yerleşimi (DESIGN.md bölüm 18; sahnenin varsayılanı): iskelet yalnızca başlangıç sektörünün giriş holüdür.
        /// İlk ana koridor oyun başında kayda yazılır (hazırdır); gerisi kapılar açıldıkça büyür. Şaft yoktur.
        /// </summary>
        public static WorldDefinition Facility { get; } = new WorldDefinition(new ISiteLayer[] { new FacilityEntranceLayer() }, true);

        /// <summary>Tesis yerleşimi mi (büyüme FacilityPlanner ile, şaft yok)?</summary>
        public bool IsFacility { get; }

        public IReadOnlyList<ISiteLayer> Layers => view;

        public WorldDefinition(IEnumerable<ISiteLayer> layers, bool facility = false)
        {
            IsFacility = facility;
            if (layers == null) throw new ArgumentNullException(nameof(layers));

            var list = new List<ISiteLayer>(layers);
            var ids = new HashSet<string>();
            var channels = new HashSet<int>();
            foreach (ISiteLayer layer in list)
            {
                if (layer == null) throw new ArgumentException("Katman listesinde boş eleman var.", nameof(layers));
                if (!ids.Add(layer.Id)) throw new ArgumentException($"Katman kimliği tekrar ediyor: {layer.Id}", nameof(layers));
                if (!channels.Add(layer.Channel))
                {
                    throw new ArgumentException($"{layer.Id}: hash kanalı ({layer.Channel}) başka bir katmanla aynı.", nameof(layers));
                }
            }

            // Kararlı sıra (List.Sort kararlı değil): Order, sonra Id.
            list.Sort((a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : string.CompareOrdinal(a.Id, b.Id));
            this.layers = list.ToArray();
            view = Array.AsReadOnly(this.layers);
        }

        /// <summary>Bu tanım ve ek katmanlar.</summary>
        public WorldDefinition With(params ISiteLayer[] extra)
        {
            var list = new List<ISiteLayer>(layers);
            list.AddRange(extra);
            return new WorldDefinition(list, IsFacility);
        }

        /// <summary>Verilen kimlikteki katman çıkarılmış tanım.</summary>
        public WorldDefinition Without(string id) =>
            new WorldDefinition(Array.FindAll(layers, layer => layer.Id != id), IsFacility);
    }
}
