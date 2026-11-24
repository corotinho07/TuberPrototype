using System;
using System.Collections.Generic;
using UnityEngine;

namespace TuberPrototype
{
    /// <summary>
    /// Gerencia eixos isometricos (Axes), limites fisicos (Boundary), ocupacao de celulas,
    /// catalogo local com RoomVibeTag e bonus de sinergia do quarto.
    /// </summary>
    public class IsometricRoomGrid : MonoBehaviour
    {
        [Header("Limites do Quarto (Boundary)")]
        [SerializeField, Min(2)] private int roomWidth = 8;
        [SerializeField, Min(2)] private int roomLength = 8;

        [Header("Eixos Isometricos (Axes)")]
        [SerializeField] private float tileWidth = 1.0f;
        [SerializeField] private float tileHeight = 0.5f;
        [SerializeField] private Vector3 gridOrigin = Vector3.zero;
        [SerializeField] private Transform itemsContainer;

        [Header("Catalogo Local de Itens")]
        [SerializeField] private List<RoomItemDefinition> itemCatalog = new List<RoomItemDefinition>();

        private string[,] occupancyGrid;
        private readonly Dictionary<string, PlacedItemData> placedItemsMap = new Dictionary<string, PlacedItemData>();
        private readonly Dictionary<string, GameObject> spawnedVisuals = new Dictionary<string, GameObject>();

        public event Action<PlacedItemData> OnItemPlaced;
        public event Action<string> OnItemRemoved;
        public event Action OnRoomLayoutChanged;

        public int RoomWidth => roomWidth;
        public int RoomLength => roomLength;
        public IReadOnlyList<RoomItemDefinition> ItemCatalog => itemCatalog;

        private void Awake()
        {
            occupancyGrid = new string[roomWidth, roomLength];
            if (itemsContainer == null)
            {
                itemsContainer = transform;
            }

            SeedDefaultCatalogIfEmpty();
        }

        private void SeedDefaultCatalogIfEmpty()
        {
            if (itemCatalog.Count > 0) return;

            itemCatalog.Add(new RoomItemDefinition
            {
                itemId = "desk_gaming",
                displayName = "Mesa Gamer RGB",
                category = ContentCategory.Gaming,
                vibeTag = RoomVibeTag.Tecnologia,
                sizeX = 2,
                sizeY = 1,
                viewsCost = 200,
                buxCost = 0,
                categoryBonusPercent = 0.20f
            });

            itemCatalog.Add(new RoomItemDefinition
            {
                itemId = "poster_comedy",
                displayName = "Quadro de Memes",
                category = ContentCategory.Comedy,
                vibeTag = RoomVibeTag.Decoracao,
                sizeX = 1,
                sizeY = 1,
                viewsCost = 100,
                buxCost = 0,
                categoryBonusPercent = 0.15f
            });

            itemCatalog.Add(new RoomItemDefinition
            {
                itemId = "mic_studio",
                displayName = "Microfone Condensador",
                category = ContentCategory.Music,
                vibeTag = RoomVibeTag.Audio,
                sizeX = 1,
                sizeY = 1,
                viewsCost = 150,
                buxCost = 0,
                categoryBonusPercent = 0.15f
            });

            itemCatalog.Add(new RoomItemDefinition
            {
                itemId = "ring_light",
                displayName = "Ring Light Pro",
                category = ContentCategory.Lifestyle,
                vibeTag = RoomVibeTag.Iluminacao,
                sizeX = 1,
                sizeY = 1,
                viewsCost = 150,
                buxCost = 0,
                categoryBonusPercent = 0.15f
            });
        }

        public bool TryGetItemDefinition(string itemId, out RoomItemDefinition definition)
        {
            for (int i = 0; i < itemCatalog.Count; i++)
            {
                if (itemCatalog[i].itemId == itemId)
                {
                    definition = itemCatalog[i];
                    return true;
                }
            }

            definition = default;
            return false;
        }

        public Vector3 GridToWorld(Vector2Int gridPos)
        {
            float worldX = (gridPos.x - gridPos.y) * (tileWidth * 0.5f);
            float worldY = (gridPos.x + gridPos.y) * (tileHeight * 0.5f);
            return gridOrigin + new Vector3(worldX, worldY, 0f);
        }

        public Vector2Int WorldToGrid(Vector3 worldPos)
        {
            Vector3 local = worldPos - gridOrigin;
            float halfW = tileWidth * 0.5f;
            float halfH = tileHeight * 0.5f;

            float gx = (local.x / halfW + local.y / halfH) * 0.5f;
            float gy = (local.y / halfH - local.x / halfW) * 0.5f;

            return new Vector2Int(Mathf.RoundToInt(gx), Mathf.RoundToInt(gy));
        }

        public Vector2Int GetEffectiveSize(RoomItemDefinition item, bool rotated)
        {
            int sx = Mathf.Max(1, item.sizeX);
            int sy = Mathf.Max(1, item.sizeY);
            return rotated ? new Vector2Int(sy, sx) : new Vector2Int(sx, sy);
        }

        public bool IsWithinBoundary(Vector2Int origin, Vector2Int size)
        {
            return origin.x >= 0 &&
                   origin.y >= 0 &&
                   origin.x + size.x <= roomWidth &&
                   origin.y + size.y <= roomLength;
        }

        public bool CanPlaceItem(RoomItemDefinition item, Vector2Int origin, bool rotated)
        {
            Vector2Int size = GetEffectiveSize(item, rotated);
            if (!IsWithinBoundary(origin, size)) return false;

            for (int x = origin.x; x < origin.x + size.x; x++)
            {
                for (int y = origin.y; y < origin.y + size.y; y++)
                {
                    if (!string.IsNullOrEmpty(occupancyGrid[x, y]))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        public bool TryPlaceItem(string itemId, Vector2Int origin, bool rotated, out PlacedItemData placedData)
        {
            placedData = null;

            if (!TryGetItemDefinition(itemId, out RoomItemDefinition def)) return false;
            if (!CanPlaceItem(def, origin, rotated)) return false;

            placedData = new PlacedItemData
            {
                instanceId = Guid.NewGuid().ToString("N"),
                itemId = def.itemId,
                gridX = origin.x,
                gridY = origin.y,
                rotated = rotated,
                category = def.category,
                vibeTag = def.vibeTag,
                categoryBonusPercent = def.categoryBonusPercent
            };

            CommitItemToGrid(def, placedData);
            OnItemPlaced?.Invoke(placedData);
            OnRoomLayoutChanged?.Invoke();
            return true;
        }

        public bool RemoveItem(string instanceId)
        {
            if (!placedItemsMap.TryGetValue(instanceId, out _)) return false;

            for (int x = 0; x < roomWidth; x++)
            {
                for (int y = 0; y < roomLength; y++)
                {
                    if (occupancyGrid[x, y] == instanceId)
                    {
                        occupancyGrid[x, y] = null;
                    }
                }
            }

            if (spawnedVisuals.TryGetValue(instanceId, out GameObject visual))
            {
                if (visual != null) Destroy(visual);
                spawnedVisuals.Remove(instanceId);
            }

            placedItemsMap.Remove(instanceId);
            OnItemRemoved?.Invoke(instanceId);
            OnRoomLayoutChanged?.Invoke();
            return true;
        }

        public float GetCategorySynergyBonus(ContentCategory category)
        {
            float totalBonus = 0f;
            foreach (PlacedItemData item in placedItemsMap.Values)
            {
                if (item.category == category)
                {
                    totalBonus += item.categoryBonusPercent;
                }
            }
            return totalBonus;
        }

        public List<PlacedItemData> ExportRoomLayout()
        {
            return new List<PlacedItemData>(placedItemsMap.Values);
        }

        public void RestoreRoomLayout(List<PlacedItemData> savedItems)
        {
            ClearRoom();
            if (savedItems == null) return;

            for (int i = 0; i < savedItems.Count; i++)
            {
                PlacedItemData saved = savedItems[i];
                if (!TryGetItemDefinition(saved.itemId, out RoomItemDefinition def)) continue;

                Vector2Int origin = new Vector2Int(saved.gridX, saved.gridY);
                if (!CanPlaceItem(def, origin, saved.rotated)) continue;

                if (string.IsNullOrEmpty(saved.instanceId))
                {
                    saved.instanceId = Guid.NewGuid().ToString("N");
                }

                CommitItemToGrid(def, saved);
            }

            OnRoomLayoutChanged?.Invoke();
        }

        private void CommitItemToGrid(RoomItemDefinition def, PlacedItemData data)
        {
            Vector2Int origin = new Vector2Int(data.gridX, data.gridY);
            Vector2Int size = GetEffectiveSize(def, data.rotated);

            for (int x = origin.x; x < origin.x + size.x; x++)
            {
                for (int y = origin.y; y < origin.y + size.y; y++)
                {
                    occupancyGrid[x, y] = data.instanceId;
                }
            }

            placedItemsMap[data.instanceId] = data;
            SpawnVisualForItem(def, data, origin, size);
        }

        private void SpawnVisualForItem(RoomItemDefinition def, PlacedItemData data, Vector2Int origin, Vector2Int size)
        {
            Vector3 minCorner = GridToWorld(origin);
            Vector3 maxCorner = GridToWorld(origin + size - Vector2Int.one);
            Vector3 centerPos = (minCorner + maxCorner) * 0.5f;

            GameObject visual;
            if (def.prefab != null)
            {
                visual = Instantiate(def.prefab, centerPos, Quaternion.identity, itemsContainer);
            }
            else
            {
                visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
                visual.transform.SetParent(itemsContainer);
                visual.transform.position = centerPos;
                visual.transform.localScale = new Vector3(tileWidth * 0.45f * size.x, tileHeight * 0.8f, tileWidth * 0.45f * size.y);
            }

            visual.name = $"{def.itemId}_{origin.x}_{origin.y}";

            if (data.rotated)
            {
                Vector3 scale = visual.transform.localScale;
                scale.x = -Mathf.Abs(scale.x);
                visual.transform.localScale = scale;
            }

            SpriteRenderer sr = visual.GetComponentInChildren<SpriteRenderer>();
            if (sr != null)
            {
                sr.sortingOrder = -(origin.x + origin.y) * 10;
            }

            spawnedVisuals[data.instanceId] = visual;
        }

        private void ClearRoom()
        {
            occupancyGrid = new string[roomWidth, roomLength];
            foreach (GameObject visual in spawnedVisuals.Values)
            {
                if (visual != null) Destroy(visual);
            }

            spawnedVisuals.Clear();
            placedItemsMap.Clear();
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.2f, 0.85f, 1f, 0.45f);
            for (int x = 0; x < roomWidth; x++)
            {
                for (int y = 0; y < roomLength; y++)
                {
                    Vector3 center = GridToWorld(new Vector2Int(x, y));
                    Vector3 top = center + new Vector3(0f, tileHeight * 0.5f, 0f);
                    Vector3 right = center + new Vector3(tileWidth * 0.5f, 0f, 0f);
                    Vector3 bottom = center - new Vector3(0f, tileHeight * 0.5f, 0f);
                    Vector3 left = center - new Vector3(tileWidth * 0.5f, 0f, 0f);

                    Gizmos.DrawLine(top, right);
                    Gizmos.DrawLine(right, bottom);
                    Gizmos.DrawLine(bottom, left);
                    Gizmos.DrawLine(left, top);
                }
            }
        }
    }
}
