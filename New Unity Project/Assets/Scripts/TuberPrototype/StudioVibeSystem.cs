using System;
using System.Collections.Generic;
using UnityEngine;

namespace TuberPrototype
{
    /// <summary>
    /// Gerencia a mecanica "Vibe do Estudio" (Razao e Proporcao entre tags de decoracao).
    /// Desbloqueia conforme o nivel do canal e aplica multiplicador de audiencia quando a proporcao e exata.
    /// </summary>
    public class StudioVibeSystem : MonoBehaviour
    {
        [Header("Referencias")]
        [SerializeField] private IsometricRoomGrid roomGrid;
        [SerializeField] private TuberProgressionSystem progressionSystem;

        [Header("Progressao de Dificuldade")]
        [Tooltip("Nivel minimo do canal para exigir razoes entre itens.")]
        [SerializeField] private int unlockAtChannelLevel = 2;

        [Header("Exigencia Atual")]
        [SerializeField] private StudioVibeRequirement currentRequirement;

        private StudioVibeStatus currentStatus;

        public event Action<StudioVibeStatus> OnStudioVibeUpdated;

        public StudioVibeStatus CurrentStatus => currentStatus;

        private void Awake()
        {
            if (roomGrid == null) roomGrid = FindSceneObject<IsometricRoomGrid>();
            if (progressionSystem == null) progressionSystem = FindSceneObject<TuberProgressionSystem>();
        }

        private void OnEnable()
        {
            if (roomGrid != null) roomGrid.OnRoomLayoutChanged += EvaluateStudioVibe;
            if (progressionSystem != null) progressionSystem.OnLevelUp += HandleLevelUp;
        }

        private void OnDisable()
        {
            if (roomGrid != null) roomGrid.OnRoomLayoutChanged -= EvaluateStudioVibe;
            if (progressionSystem != null) progressionSystem.OnLevelUp -= HandleLevelUp;
        }

        private void Start()
        {
            int level = progressionSystem != null ? progressionSystem.GameState.playerLevel : 1;
            if (currentRequirement == null || currentRequirement.ratioA <= 0)
            {
                currentRequirement = FriendlyMathGenerator.GenerateStudioVibe(level);
            }
            EvaluateStudioVibe();
        }

        public void RotateRequirementForCurrentLevel()
        {
            int level = progressionSystem != null ? progressionSystem.GameState.playerLevel : 1;
            currentRequirement = FriendlyMathGenerator.GenerateStudioVibe(level);
            EvaluateStudioVibe();
        }

        /// <summary>
        /// Verifica proporcao exata via multiplicacao cruzada:
        /// countA / countB == ratioA / ratioB <=> countA * ratioB == countB * ratioA.
        /// </summary>
        public void EvaluateStudioVibe()
        {
            int level = progressionSystem != null ? progressionSystem.GameState.playerLevel : 1;
            bool unlocked = level >= unlockAtChannelLevel;

            int countA = 0;
            int countB = 0;

            if (roomGrid != null && currentRequirement != null)
            {
                List<PlacedItemData> layout = roomGrid.ExportRoomLayout();
                for (int i = 0; i < layout.Count; i++)
                {
                    if (!roomGrid.TryGetItemDefinition(layout[i].itemId, out RoomItemDefinition def)) continue;

                    if (def.vibeTag == currentRequirement.tagA) countA++;
                    else if (def.vibeTag == currentRequirement.tagB) countB++;
                }
            }

            bool exactRatioMet = unlocked &&
                                 currentRequirement != null &&
                                 countA > 0 &&
                                 countB > 0 &&
                                 (countA * currentRequirement.ratioB == countB * currentRequirement.ratioA);

            currentStatus = new StudioVibeStatus
            {
                requirement = currentRequirement,
                currentCountA = countA,
                currentCountB = countB,
                isUnlocked = unlocked,
                isExactProportionMet = exactRatioMet,
                activeMultiplier = exactRatioMet ? currentRequirement.audienceMultiplier : 1.0f
            };

            OnStudioVibeUpdated?.Invoke(currentStatus);
        }

        private void HandleLevelUp(int newLevel)
        {
            if (newLevel == unlockAtChannelLevel || newLevel == 3 || newLevel == 5)
            {
                currentRequirement = FriendlyMathGenerator.GenerateStudioVibe(newLevel);
            }
            EvaluateStudioVibe();
        }

        private static T FindSceneObject<T>() where T : UnityEngine.Object
        {
#if UNITY_2022_2_OR_NEWER
            return FindFirstObjectByType<T>();
#else
            return FindObjectOfType<T>();
#endif
        }
    }
}
