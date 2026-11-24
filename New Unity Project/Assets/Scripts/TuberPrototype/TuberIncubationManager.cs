using System;
using System.Collections.Generic;
using UnityEngine;

namespace TuberPrototype
{
    /// <summary>
    /// Gerencia incubacao de ovos (mascotes) e fila de entregas com calculo de tempo offline,
    /// aceleracao por categoria de video e skip via BUX.
    /// </summary>
    public class TuberIncubationManager : MonoBehaviour
    {
        [Header("Referencias")]
        [SerializeField] private TuberProgressionSystem progressionSystem;

        [Header("Configuracao de Incubacao e Entregas")]
        [SerializeField, Min(1)] private int maxEggSlots = 3;
        [SerializeField, Min(1)] private int maxDeliverySlots = 3;
        [SerializeField] private float videoCategoryBoostSeconds = 120f;
        [SerializeField] private float buxCostPerMinuteSkip = 1.5f;

        [Header("Estado Atual")]
        [SerializeField] private Module4SavePayload state = new Module4SavePayload();

        public event Action<EggIncubationSlot> OnEggUpdated;
        public event Action<PetData> OnEggHatched;
        public event Action<DeliveryOrderData> OnDeliveryCompleted;
        public event Action<string> OnIncubationAlert;

        public IReadOnlyList<EggIncubationSlot> ActiveEggs => state.activeEggs;
        public IReadOnlyList<PetData> UnlockedPets => state.unlockedPets;
        public IReadOnlyList<DeliveryOrderData> DeliveryQueue => state.deliveryQueue;

        private void Awake()
        {
            if (progressionSystem == null)
            {
                progressionSystem = FindSceneObject<TuberProgressionSystem>();
            }
        }

        private void OnEnable()
        {
            if (progressionSystem != null)
            {
                progressionSystem.OnVideoCompleted += HandleVideoCompleted;
            }
        }

        private void OnDisable()
        {
            if (progressionSystem != null)
            {
                progressionSystem.OnVideoCompleted -= HandleVideoCompleted;
            }
        }

        private void Start()
        {
            SyncOfflineProgress();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            long nowUtc = GetCurrentUnixTime();

            TickEggs(dt, nowUtc);
            TickDeliveries(nowUtc);
        }

        #region Incubacao de Ovos

        public bool StartEggIncubation(EggRarity rarity, float durationSeconds = 300f, int buxCost = 0)
        {
            if (state.activeEggs.Count >= maxEggSlots)
            {
                OnIncubationAlert?.Invoke("Todos os ninhos de incubacao estao ocupados.");
                return false;
            }

            if (buxCost > 0 && progressionSystem != null && !progressionSystem.TrySpendCurrency(CurrencyType.Bux, buxCost))
            {
                OnIncubationAlert?.Invoke("BUX insuficiente para adquirir este ovo.");
                return false;
            }

            EggIncubationSlot slot = new EggIncubationSlot
            {
                slotId = Guid.NewGuid().ToString("N"),
                rarity = rarity,
                favoriteCategory = PickRandomCategory(),
                requiredSeconds = Mathf.Max(5f, durationSeconds),
                accumulatedProgressSeconds = 0f,
                lastSyncUtcTimestamp = GetCurrentUnixTime(),
                isReadyToHatch = false
            };

            state.activeEggs.Add(slot);
            OnEggUpdated?.Invoke(slot);
            OnIncubationAlert?.Invoke($"Ovo {rarity} incubado! Tema favorito: {slot.favoriteCategory}.");
            return true;
        }

        public bool ClaimHatchedEgg(string slotId, out PetData hatchedPet)
        {
            hatchedPet = null;
            int index = state.activeEggs.FindIndex(e => e.slotId == slotId);
            if (index < 0) return false;

            EggIncubationSlot slot = state.activeEggs[index];
            if (!slot.isReadyToHatch)
            {
                OnIncubationAlert?.Invoke($"Ovo ainda em incubacao ({slot.RemainingSeconds:0}s restantes).");
                return false;
            }

            hatchedPet = GeneratePetReward(slot.rarity, slot.favoriteCategory);
            state.unlockedPets.Add(hatchedPet);
            state.activeEggs.RemoveAt(index);

            OnEggHatched?.Invoke(hatchedPet);
            OnIncubationAlert?.Invoke($"Mascote obtido: {hatchedPet.displayName} (+{hatchedPet.passiveBonusPercent * 100f:0}% {hatchedPet.bonusCategory})!");
            return true;
        }

        public bool TrySpeedUpEggWithBux(string slotId)
        {
            EggIncubationSlot slot = state.activeEggs.Find(e => e.slotId == slotId);
            if (slot == null || slot.isReadyToHatch || progressionSystem == null) return false;

            int buxCost = CalculateSkipBuxCost(slot.RemainingSeconds);
            if (!progressionSystem.TrySpendCurrency(CurrencyType.Bux, buxCost))
            {
                OnIncubationAlert?.Invoke($"Necessario {buxCost} BUX para chocar imediatamente.");
                return false;
            }

            slot.accumulatedProgressSeconds = slot.requiredSeconds;
            slot.isReadyToHatch = true;
            slot.lastSyncUtcTimestamp = GetCurrentUnixTime();
            OnEggUpdated?.Invoke(slot);
            return true;
        }

        public void ApplyVideoCategorySynergy(ContentCategory publishedCategory)
        {
            for (int i = 0; i < state.activeEggs.Count; i++)
            {
                EggIncubationSlot slot = state.activeEggs[i];
                if (slot.isReadyToHatch || slot.favoriteCategory != publishedCategory) continue;

                slot.accumulatedProgressSeconds = Mathf.Min(
                    slot.requiredSeconds,
                    slot.accumulatedProgressSeconds + videoCategoryBoostSeconds
                );

                if (slot.accumulatedProgressSeconds >= slot.requiredSeconds)
                {
                    slot.isReadyToHatch = true;
                }

                OnEggUpdated?.Invoke(slot);
                OnIncubationAlert?.Invoke($"Video de {publishedCategory} acelerou um ovo em {videoCategoryBoostSeconds:0}s!");
            }
        }

        private void TickEggs(float deltaTime, long nowUtc)
        {
            for (int i = 0; i < state.activeEggs.Count; i++)
            {
                EggIncubationSlot slot = state.activeEggs[i];
                if (slot.isReadyToHatch) continue;

                slot.accumulatedProgressSeconds += deltaTime;
                slot.lastSyncUtcTimestamp = nowUtc;

                if (slot.accumulatedProgressSeconds >= slot.requiredSeconds)
                {
                    slot.accumulatedProgressSeconds = slot.requiredSeconds;
                    slot.isReadyToHatch = true;
                    OnEggUpdated?.Invoke(slot);
                }
            }
        }

        #endregion

        #region Fila de Entregas (Shipping / Renderizacao)

        public bool QueueItemDelivery(string itemId, float deliveryDurationSeconds, double viewsCost)
        {
            if (state.deliveryQueue.Count >= maxDeliverySlots)
            {
                OnIncubationAlert?.Invoke("Fila de entregas cheia.");
                return false;
            }

            if (progressionSystem != null && !progressionSystem.TrySpendCurrency(CurrencyType.Views, viewsCost))
            {
                OnIncubationAlert?.Invoke("Views insuficientes para encomendar item.");
                return false;
            }

            DeliveryOrderData order = new DeliveryOrderData
            {
                orderId = Guid.NewGuid().ToString("N"),
                itemId = itemId,
                startUtcTimestamp = GetCurrentUnixTime(),
                durationSeconds = Mathf.Max(5f, deliveryDurationSeconds),
                bonusSkippedSeconds = 0f,
                isCompleted = false
            };

            state.deliveryQueue.Add(order);
            OnIncubationAlert?.Invoke($"Entrega de '{itemId}' iniciada ({deliveryDurationSeconds / 60f:0.#} min).");
            return true;
        }

        public string GetFirstActiveDeliveryOrderId()
        {
            for (int i = 0; i < state.deliveryQueue.Count; i++)
            {
                if (!state.deliveryQueue[i].isCompleted)
                {
                    return state.deliveryQueue[i].orderId;
                }
            }
            return null;
        }

        public bool TrySpeedUpDeliveryWithBux(string orderId)
        {
            DeliveryOrderData order = state.deliveryQueue.Find(o => o.orderId == orderId);
            if (order == null || order.isCompleted || progressionSystem == null) return false;

            float remaining = order.GetRemainingSeconds(GetCurrentUnixTime());
            int buxCost = CalculateSkipBuxCost(remaining);

            if (!progressionSystem.TrySpendCurrency(CurrencyType.Bux, buxCost))
            {
                OnIncubationAlert?.Invoke($"Necessario {buxCost} BUX para acelerar a entrega.");
                return false;
            }

            order.bonusSkippedSeconds += remaining;
            order.isCompleted = true;
            OnDeliveryCompleted?.Invoke(order);
            return true;
        }

        private void TickDeliveries(long nowUtc)
        {
            for (int i = 0; i < state.deliveryQueue.Count; i++)
            {
                DeliveryOrderData order = state.deliveryQueue[i];
                if (order.isCompleted) continue;

                if (order.GetRemainingSeconds(nowUtc) <= 0f)
                {
                    order.isCompleted = true;
                    OnDeliveryCompleted?.Invoke(order);
                    OnIncubationAlert?.Invoke($"Entrega concluida: {order.itemId} pronto para resgate!");
                }
            }
        }

        #endregion

        #region Sincronizacao Offline e Persistencia

        public void SyncOfflineProgress()
        {
            long nowUtc = GetCurrentUnixTime();

            for (int i = 0; i < state.activeEggs.Count; i++)
            {
                EggIncubationSlot slot = state.activeEggs[i];
                if (slot.isReadyToHatch) continue;

                long offlineDelta = Math.Max(0L, nowUtc - slot.lastSyncUtcTimestamp);
                slot.accumulatedProgressSeconds = Mathf.Min(
                    slot.requiredSeconds,
                    slot.accumulatedProgressSeconds + offlineDelta
                );
                slot.lastSyncUtcTimestamp = nowUtc;

                if (slot.accumulatedProgressSeconds >= slot.requiredSeconds)
                {
                    slot.isReadyToHatch = true;
                }

                OnEggUpdated?.Invoke(slot);
            }

            TickDeliveries(nowUtc);
        }

        public float GetTotalPetBonusForCategory(ContentCategory category)
        {
            float bonus = 0f;
            for (int i = 0; i < state.unlockedPets.Count; i++)
            {
                if (state.unlockedPets[i].bonusCategory == category)
                {
                    bonus += state.unlockedPets[i].passiveBonusPercent;
                }
            }
            return bonus;
        }

        public string ExportModule4Json()
        {
            SyncOfflineProgress();
            return JsonUtility.ToJson(state, true);
        }

        public void LoadModule4Json(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return;

            Module4SavePayload loaded = JsonUtility.FromJson<Module4SavePayload>(json);
            if (loaded == null) return;

            state = loaded;
            SyncOfflineProgress();
        }

        private void HandleVideoCompleted(ActiveVideoData video, double earnedViews)
        {
            if (video == null) return;
            ApplyVideoCategorySynergy(video.category);
        }

        private int CalculateSkipBuxCost(float remainingSeconds)
        {
            float minutes = remainingSeconds / 60f;
            return Mathf.Max(1, Mathf.CeilToInt(minutes * buxCostPerMinuteSkip));
        }

        private static PetData GeneratePetReward(EggRarity rarity, ContentCategory category)
        {
            float bonus = rarity switch
            {
                EggRarity.Common => 0.05f,
                EggRarity.Rare => 0.12f,
                EggRarity.Crystal => 0.25f,
                _ => 0.05f
            };

            return new PetData
            {
                petId = Guid.NewGuid().ToString("N"),
                displayName = $"Pixeling {rarity} ({category})",
                rarity = rarity,
                bonusCategory = category,
                passiveBonusPercent = bonus
            };
        }

        private static long GetCurrentUnixTime() => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        private static ContentCategory PickRandomCategory()
        {
            Array values = Enum.GetValues(typeof(ContentCategory));
            return (ContentCategory)values.GetValue(UnityEngine.Random.Range(0, values.Length));
        }

        private static T FindSceneObject<T>() where T : UnityEngine.Object
        {
#if UNITY_2022_2_OR_NEWER
            return FindFirstObjectByType<T>();
#else
            return FindObjectOfType<T>();
#endif
        }

        #endregion
    }
}
