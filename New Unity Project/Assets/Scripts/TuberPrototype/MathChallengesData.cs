using System;
using System.Collections.Generic;
using UnityEngine;

namespace TuberPrototype
{
    public enum DifficultyTier
    {
        Tier1_Basico = 1,        // Niveis 1-2: 10%, 20%, 50% | Razao 1:2
        Tier2_Intermediario = 2, // Niveis 3-4: 25%, 30%, 40%, 75%, 80% | Razoes 2:3, 3:2 | Fracoes 1/3, 1/4
        Tier3_Avancado = 3       // Nivel 5+: Combinacoes completas, 3:4, 2:5 e pacotes da loja
    }

    public enum RoomVibeTag
    {
        Tecnologia,
        Decoracao,
        Audio,
        Iluminacao
    }

    public enum RenderCardType
    {
        Percentage,
        Fraction,
        FixedMinutes
    }

    public enum SponsorBasisType
    {
        PercentOfSubscribers,
        PercentOfLastVideoProfit
    }

    #region 1. Criacao de Videos (Porcentagem)

    [Serializable]
    public class VideoProposal
    {
        public string proposalId;
        public string title;
        public ContentCategory category;
        public int baseViews;
        public int trendBonusPercent;

        public int ExpectedViews => Mathf.RoundToInt(baseViews * (1f + trendBonusPercent / 100f));

        public string GetDisplayDescription() =>
            $"{title} ({category}): base {baseViews:N0} views + {trendBonusPercent}% de tendencia";
    }

    [Serializable]
    public class VideoChallengePair
    {
        public VideoProposal optionA;
        public VideoProposal optionB;

        public bool IsOptionOptimal(VideoProposal chosen)
        {
            if (chosen == null || optionA == null || optionB == null) return false;
            int maxViews = Mathf.Max(optionA.ExpectedViews, optionB.ExpectedViews);
            return chosen.ExpectedViews >= maxViews;
        }
    }

    #endregion

    #region 2. Vibe do Estudio (Razao e Proporcao)

    [Serializable]
    public class StudioVibeRequirement
    {
        public string audienceName;
        public RoomVibeTag tagA;
        public int ratioA;
        public RoomVibeTag tagB;
        public int ratioB;
        public float audienceMultiplier = 1.5f;

        public string GetRequirementDescription() =>
            $"{audienceName} exige razao {ratioA}:{ratioB} ({ratioA} {tagA} para cada {ratioB} {tagB})";
    }

    [Serializable]
    public struct StudioVibeStatus
    {
        public StudioVibeRequirement requirement;
        public int currentCountA;
        public int currentCountB;
        public bool isUnlocked;
        public bool isExactProportionMet;
        public float activeMultiplier;
    }

    #endregion

    #region 3. Contratos de Patrocinio e Promocoes da Loja (Porcentagem)

    [Serializable]
    public class SponsorOffer
    {
        public string sponsorName;
        public SponsorBasisType basisType;
        public int percentage;
        public int referenceBaseValue;
        public int calculatedPayoutViews;

        public string GetDisplayDescription()
        {
            string sourceLabel = basisType == SponsorBasisType.PercentOfSubscribers
                ? "do seu total atual de inscritos"
                : "do lucro do seu ultimo video";

            return $"{sponsorName}: paga {percentage}% {sourceLabel} em Views";
        }
    }

    [Serializable]
    public class SponsorChallengePair
    {
        public SponsorOffer offerA;
        public SponsorOffer offerB;

        public bool IsOfferOptimal(SponsorOffer chosen)
        {
            if (chosen == null || offerA == null || offerB == null) return false;
            int bestPayout = Mathf.Max(offerA.calculatedPayoutViews, offerB.calculatedPayoutViews);
            return chosen.calculatedPayoutViews >= bestPayout;
        }
    }

    [Serializable]
    public class ShopDealOption
    {
        public string itemId;
        public string label;
        public int quantity;
        public int unitBasePrice;
        public int discountPercent;

        public int GrossTotal => quantity * unitBasePrice;
        public int FinalTotalCost => Mathf.RoundToInt(GrossTotal * (1f - discountPercent / 100f));
        public float EffectiveUnitCost => quantity > 0 ? (float)FinalTotalCost / quantity : FinalTotalCost;

        public string GetDisplayDescription() =>
            $"{label}: {quantity}x ({unitBasePrice:N0} cada) com {discountPercent}% de desconto no total";
    }

    [Serializable]
    public class ShopPromotionPair
    {
        public ShopDealOption bundleOffer;
        public ShopDealOption singleItemOffer;

        public bool HasBestUnitValue(ShopDealOption chosen)
        {
            if (chosen == null || bundleOffer == null || singleItemOffer == null) return false;
            float bestUnitPrice = Mathf.Min(bundleOffer.EffectiveUnitCost, singleItemOffer.EffectiveUnitCost);
            return chosen.EffectiveUnitCost <= bestUnitPrice + 0.01f;
        }
    }

    #endregion

    #region 4. Otimizacao de Renderizacao / Entregas (Razao e Porcentagem Sucessiva)

    [Serializable]
    public class RenderReductionCard
    {
        public string cardId;
        public RenderCardType cardType;
        public int percentageValue;
        public int fractionNumerator;
        public int fractionDenominator;
        public int fixedMinutesValue;

        public float CalculateMinutesReduced(float currentRemainingMinutes)
        {
            if (currentRemainingMinutes <= 0f) return 0f;

            float reduction = cardType switch
            {
                RenderCardType.Percentage => currentRemainingMinutes * (percentageValue / 100f),
                RenderCardType.Fraction => fractionDenominator > 0
                    ? currentRemainingMinutes * ((float)fractionNumerator / fractionDenominator)
                    : 0f,
                RenderCardType.FixedMinutes => fixedMinutesValue,
                _ => 0f
            };

            return Mathf.Min(currentRemainingMinutes, reduction);
        }

        public string GetDisplayLabel()
        {
            return cardType switch
            {
                RenderCardType.Percentage => $"Reduzir {percentageValue}% do tempo",
                RenderCardType.Fraction => $"Reduzir {fractionNumerator}/{fractionDenominator} do tempo",
                RenderCardType.FixedMinutes => $"Reduzir {fixedMinutesValue} minutos fixos",
                _ => "Otimizar"
            };
        }
    }

    [Serializable]
    public class RenderOptimizationHand
    {
        public string orderId;
        public float currentRemainingMinutes;
        public List<RenderReductionCard> cards = new List<RenderReductionCard>();

        public bool IsCardOptimal(RenderReductionCard chosen)
        {
            if (chosen == null || cards == null || cards.Count == 0) return false;

            float bestCut = 0f;
            for (int i = 0; i < cards.Count; i++)
            {
                float cut = cards[i].CalculateMinutesReduced(currentRemainingMinutes);
                if (cut > bestCut) bestCut = cut;
            }

            float chosenCut = chosen.CalculateMinutesReduced(currentRemainingMinutes);
            return chosenCut >= bestCut - 0.01f;
        }
    }

    #endregion
}
