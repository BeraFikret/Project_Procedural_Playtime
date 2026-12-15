using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Dünya verisini Gizmos ile çizer: hedefin çevresindeki chunk'ların duvarları, chunk sınırları
    /// ve orijin hücresi. Sadece önizlemedir; GameObject ya da collider üretmez.
    /// </summary>
    public class ChunkGizmoPreview : MonoBehaviour
    {
        private const float WallThickness = 0.2f;

        // Bu hücre sayısının ötesinde int ve float güvenli değildir; çizim atlanır.
        private const double MaxDrawableCell = 1e8;

        private static readonly Color WallColor = Color.white;
        private static readonly Color ChunkBorderColor = Color.cyan;
        private static readonly Color OriginCellColor = Color.green;

        [Tooltip("Çevresi çizilecek obje. Boşsa bu objenin kendi konumu kullanılır.")]
        [SerializeField] private Transform target;
        [SerializeField] private int worldSeed = 12345;
        [Tooltip("Merkez chunk'ın her yönünde çizilecek chunk sayısı (1-6).")]
        [SerializeField] private int chunkRadius = 2;
        [SerializeField] private float cellSizeMeters = 4f;
        [SerializeField] private float wallHeight = 3f;
        [SerializeField] private int cacheCapacity = 128;

        private WorldSettings settings;
        private ChunkDataCache cache;

        private void OnValidate()
        {
            chunkRadius = Mathf.Clamp(chunkRadius, 1, 6);
            cellSizeMeters = Mathf.Clamp(cellSizeMeters, 0.5f, 100f);
            wallHeight = Mathf.Clamp(wallHeight, 0.1f, 100f);
            cacheCapacity = Mathf.Clamp(cacheCapacity, 1, 4096);

            // Ayar değişti; önbellek bir sonraki çizimde yeni ayarlarla kurulur.
            cache = null;
        }

        // Boş görünse de gereklidir: Inspector'daki aç/kapa kutusu bu tür bir metot varsa çıkar.
        private void OnEnable()
        {
        }

        private void OnDrawGizmos()
        {
            // Gizmos, bileşen kapalıyken de çağrılabilir.
            if (!enabled) return;

            EnsureCache();

            Vector3 position = target != null ? target.position : transform.position;

            // Ters yazılan koşul NaN'ı da yakalar.
            double maxPosition = MaxDrawableCell * cellSizeMeters;
            if (!(Mathf.Abs(position.x) < maxPosition && Mathf.Abs(position.z) < maxPosition))
            {
                return;
            }

            CellCoord cell = WorldMath.WorldToCell(position.x, position.z, settings.CellSizeMeters);
            ChunkCoord center = WorldMath.CellToChunk(cell, settings.ChunkSizeInCells);

            for (int y = center.Y - chunkRadius; y <= center.Y + chunkRadius; y++)
            {
                for (int x = center.X - chunkRadius; x <= center.X + chunkRadius; x++)
                {
                    DrawChunk(cache.Get(new ChunkCoord(x, y)));
                }
            }

            DrawOriginCell();
        }

        private void EnsureCache()
        {
            if (cache != null) return;

            settings = new WorldSettings(cellSizeMeters: cellSizeMeters);

            // Kapasite görünen chunk sayısından küçük olursa LRU her karede hepsini atıp
            // yeniden üretir; bu yüzden en az görünen alan kadar yer ayrılır.
            int visibleSide = 2 * chunkRadius + 1;
            int capacity = Mathf.Max(cacheCapacity, visibleSide * visibleSide);
            cache = new ChunkDataCache(capacity, settings, worldSeed);
        }

        private void DrawChunk(ChunkData chunk)
        {
            int size = chunk.SizeInCells;
            CellCoord origin = WorldMath.ChunkOriginCell(chunk.Coord, size);
            float cs = cellSizeMeters;
            float centerY = wallHeight * 0.5f;

            // Köşelerde boşluk kalmasın diye duvar, kenardan kalınlık kadar uzundur.
            var northSize = new Vector3(cs + WallThickness, wallHeight, WallThickness);
            var eastSize = new Vector3(WallThickness, wallHeight, cs + WallThickness);

            Gizmos.color = WallColor;
            for (int localY = 0; localY < size; localY++)
            {
                for (int localX = 0; localX < size; localX++)
                {
                    // Hücre dünyada X [x*cs, (x+1)*cs], Z [y*cs, (y+1)*cs] alanını kaplar.
                    float x = origin.X + localX;
                    float y = origin.Y + localY;

                    if (chunk.HasNorthWall(localX, localY))
                    {
                        Gizmos.DrawWireCube(new Vector3((x + 0.5f) * cs, centerY, (y + 1f) * cs), northSize);
                    }

                    if (chunk.HasEastWall(localX, localY))
                    {
                        Gizmos.DrawWireCube(new Vector3((x + 1f) * cs, centerY, (y + 0.5f) * cs), eastSize);
                    }
                }
            }

            // Sınır, duvarlardan ayırt edilsin diye duvar yüksekliğinin biraz üstüne kadar çıkar.
            float chunkMeters = size * cs;
            float borderHeight = wallHeight + 0.5f;
            Gizmos.color = ChunkBorderColor;
            Gizmos.DrawWireCube(
                new Vector3(origin.X * cs + chunkMeters * 0.5f, borderHeight * 0.5f, origin.Y * cs + chunkMeters * 0.5f),
                new Vector3(chunkMeters, borderHeight, chunkMeters));
        }

        private void DrawOriginCell()
        {
            float cs = cellSizeMeters;
            Gizmos.color = OriginCellColor;
            Gizmos.DrawWireCube(new Vector3(cs * 0.5f, 0.05f, cs * 0.5f), new Vector3(cs, 0.1f, cs));
        }
    }
}
