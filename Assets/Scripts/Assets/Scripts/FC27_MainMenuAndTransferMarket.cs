using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using FC27.UltimateTeam;

namespace FC27.MenuAndMarket
{
    /// <summary>
    /// EA Sports FC 27 মেইন মেনু হাব, লাইভ ট্রান্সফার মার্কেট (কয়েন দিয়ে প্লেয়ার কেনা-বেচা)
    /// এবং প্লেয়ার ট্রেনিং / OVR আপগ্রেড সিস্টেম।
    /// File Name: FC27_MainMenuAndTransferMarket.cs
    /// </summary>
    public class FC27_MainMenuAndTransferMarket : MonoBehaviour
    {
        [Serializable]
        public class MarketListing
        {
            public FC27_PlayerCardSystem.PlayerCardData playerCard;
            public int buyNowPrice;
            public bool isSold;
        }

        [Header("=== System References ===")]
        public FC27_PlayerCardSystem cardSystem;

        [Header("=== Main Menu Panels ===")]
        public GameObject homeHubPanel;
        public GameObject squadBuilderPanel;
        public GameObject transferMarketPanel;
        public GameObject packStorePanel;
        public GameObject tournamentPanel;

        [Header("=== Top Navigation Bar UI ===")]
        public Text clubCoinsHeaderText;
        public Text teamRatingHeaderText;

        [Header("=== Transfer Market Listings ===")]
        public List<MarketListing> transferMarketPool = new List<MarketListing>();

        private void Start()
        {
            InitializeTransferMarket();
            OpenPanel(homeHubPanel);
            RefreshTopHeaderUI();
        }

        /// <summary>
        /// ১. মেইন মেনুর বিভিন্ন ট্যাব পরিবর্তন করা
        /// </summary>
        public void OpenPanel(GameObject targetPanel)
        {
            if (homeHubPanel != null) homeHubPanel.SetActive(targetPanel == homeHubPanel);
            if (squadBuilderPanel != null) squadBuilderPanel.SetActive(targetPanel == squadBuilderPanel);
            if (transferMarketPanel != null) transferMarketPanel.SetActive(targetPanel == transferMarketPanel);
            if (packStorePanel != null) packStorePanel.SetActive(targetPanel == packStorePanel);
            if (tournamentPanel != null) tournamentPanel.SetActive(targetPanel == tournamentPanel);

            RefreshTopHeaderUI();
        }

        /// <summary>
        /// ২. ট্রান্সফার মার্কেট থেকে সরাসরি পছন্দের সুপারস্টার প্লেয়ার কেনা
        /// </summary>
        public bool BuyPlayerFromMarket(int listingIndex)
        {
            if (cardSystem == null || listingIndex < 0 || listingIndex >= transferMarketPool.Count)
                return false;

            MarketListing item = transferMarketPool[listingIndex];
            if (item.isSold)
            {
                Debug.LogWarning("[TRANSFER MARKET] এই প্লেয়ারটি ইতিমধ্যে কেনা হয়ে গেছে!");
                return false;
            }

            if (cardSystem.clubCoins < item.buyNowPrice)
            {
                Debug.LogWarning("[TRANSFER MARKET] প্লেয়ারটি কেনার জন্য পর্যাপ্ত কয়েন নেই!");
                return false;
            }

            // কয়েন কেটে নিয়ে ক্লাবে প্লেয়ার কার্ড যুক্ত করা
            cardSystem.clubCoins -= item.buyNowPrice;
            cardSystem.ownedClubCards.Add(item.playerCard);
            item.isSold = true;

            RefreshTopHeaderUI();
            Debug.Log($"[TRANSFER COMPLETE] {item.playerCard.playerName} ({item.playerCard.overallRating} OVR) আপনার ক্লাবে যোগ দিয়েছেন!");
            return true;
        }

        /// <summary>
        /// ৩. কয়েন খরচ করে প্লেয়ার কার্ডের রেটিং (Training / Level Up) বাড়ানো
        /// </summary>
        public bool TrainAndUpgradePlayer(FC27_PlayerCardSystem.PlayerCardData card)
        {
            if (cardSystem == null || card == null) return false;

            int upgradeCost = card.overallRating * 35;
            if (card.overallRating >= 99 || cardSystem.clubCoins < upgradeCost)
            {
                Debug.LogWarning("[TRAINING] আপগ্রেড সম্ভব নয় (সর্বোচ্চ রেটিং অথবা পর্যাপ্ত কয়েন নেই)।");
                return false;
            }

            cardSystem.clubCoins -= upgradeCost;
            card.overallRating = Mathf.Min(99, card.overallRating + 1);
            card.pace = Mathf.Min(99, card.pace + 1);
            card.shooting = Mathf.Min(99, card.shooting + 1);
            card.dribbling = Mathf.Min(99, card.dribbling + 1);

            RefreshTopHeaderUI();
            Debug.Log($"[PLAYER UPGRADED] {card.playerName} এখন {card.overallRating} OVR!");
            return true;
        }

        /// <summary>
        /// ৪. টিমের গড় রেটিং (Team OVR) ও কয়েন UI আপডেট করা
        /// </summary>
        public void RefreshTopHeaderUI()
        {
            if (cardSystem == null) return;

            if (clubCoinsHeaderText != null)
            {
                clubCoinsHeaderText.text = $"{cardSystem.clubCoins:N0} COINS";
            }

            if (teamRatingHeaderText != null)
            {
                int totalOvr = 0;
                int count = 0;
                foreach (var c in cardSystem.activeStartingEleven)
                {
                    if (c != null)
                    {
                        totalOvr += c.overallRating;
                        count++;
                    }
                }
                int avgOvr = count > 0 ? Mathf.RoundToInt((float)totalOvr / count) : 75;
                teamRatingHeaderText.text = $"TEAM OVR: {avgOvr}";
            }
        }

        private void InitializeTransferMarket()
        {
            if (cardSystem == null || transferMarketPool.Count > 0) return;

            foreach (var card in cardSystem.cardDatabase)
            {
                int price = card.overallRating * 120;
                if (card.rarity == FC27_PlayerCardSystem.CardRarity.IconLegend) price *= 3;
                else if (card.rarity == FC27_PlayerCardSystem.CardRarity.TeamOfTheWeek) price *= 2;

                transferMarketPool.Add(new MarketListing
                {
                    playerCard = card,
                    buyNowPrice = price,
                    isSold = false
                });
            }
        }
    }
}
