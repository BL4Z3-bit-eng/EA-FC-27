using UnityEngine;
using FC27.CoreEngine;
using FC27.UltimateTeam;
using FC27.GameplaySystems;
using FC27.CareerAndSave;
using FC27.UIAndReplay;
using FC27.RulesAndSetPieces;
using FC27.GraphicsEngine;

namespace FC27.MasterSystem
{
    /// <summary>
    /// FC 27 Master Integration Bridge
    /// এই স্ক্রিপ্টটি আপনার প্রজেক্টের সবগুলো আলাদা সিস্টেমকে (Match, Cards, Audio, Replay, Referee, Save)
    /// অটোমেটিক একটি আরেকটির সাথে যুক্ত করে দেয়।
    /// File Name: FC27_MasterGameBridge.cs
    /// </summary>
    public class FC27_MasterGameBridge : MonoBehaviour
    {
        [Header("=== All FC 27 Core Modules ===")]
        public FC27_RealisticMatchController matchController;
        public FC27_PlayerCardSystem cardSystem;
        public FC27_TacticsAndAtmosphere tacticsAndAudio;
        public FC27_TournamentAndSaveSystem saveAndTournament;
        public FC27_MobileHUDAndReplay mobileHudAndReplay;
        public FC27_RefereeAndSetPieces refereeSystem;
        public FC27_HDRPGraphicsAndWeather graphicsWeather;

        [Header("=== Current Opponent Info ===")]
        public string currentBotOpponentName = "Madrid Blancos AI";

        private void Awake()
        {
            AutoFindMissingComponents();
            ConnectAllSystems();
        }

        /// <summary>
        /// একই GameObject-এ থাকা সব স্ক্রিপ্ট অটোমেটিক খুঁজে নেওয়া
        /// </summary>
        private void AutoFindMissingComponents()
        {
            if (matchController == null) matchController = GetComponent<FC27_RealisticMatchController>();
            if (cardSystem == null) cardSystem = GetComponent<FC27_PlayerCardSystem>();
            if (tacticsAndAudio == null) tacticsAndAudio = GetComponent<FC27_TacticsAndAtmosphere>();
            if (saveAndTournament == null) saveAndTournament = GetComponent<FC27_TournamentAndSaveSystem>();
            if (mobileHudAndReplay == null) mobileHudAndReplay = GetComponent<FC27_MobileHUDAndReplay>();
            if (refereeSystem == null) refereeSystem = GetComponent<FC27_RefereeAndSetPieces>();
            if (graphicsWeather == null) graphicsWeather = GetComponent<FC27_HDRPGraphicsAndWeather>();
        }

        /// <summary>
        /// সব ইভেন্ট ও ডাটা পাইপলাইন একসাথে কানেক্ট করা
        /// </summary>
        private void ConnectAllSystems()
        {
            // ১. সেভ ফাইল থেকে কয়েন লোড করে কার্ড সিস্টেমে বসানো
            if (saveAndTournament != null && cardSystem != null)
            {
                cardSystem.clubCoins = saveAndTournament.currentProfile.savedCoins;
            }

            // ২. নতুন কার্ড প্যাক ওপেন হলে অটোমেটিক JSON ফাইলে সেভ হওয়া
            if (cardSystem != null && saveAndTournament != null)
            {
                cardSystem.OnNewCardPacked += (packedCard) =>
                {
                    saveAndTournament.SaveUnlockedCard(packedCard.cardId, cardSystem.clubCoins);
                };
            }

            // ৩. স্কোয়াডের প্লেয়ার কার্ডের PAC (Pace) অনুযায়ী মাঠের প্লেয়ারের স্পিড আপডেট করা
            ApplySquadCardStatsToPitchPlayers();
        }

        public void ApplySquadCardStatsToPitchPlayers()
        {
            if (matchController == null || cardSystem == null) return;

            for (int i = 0; i < Mathf.Min(matchController.homePlayers.Count, cardSystem.activeStartingEleven.Count); i++)
            {
                var card = cardSystem.activeStartingEleven[i];
                if (card != null)
                {
                    matchController.homePlayers[i].playerName = card.playerName;
                    matchController.homePlayers[i].sprintSpeed = cardSystem.CalculateRealSprintSpeed(card);
                }
            }
        }

        /// <summary>
        /// গোল হলে অডিও, কমেন্ট্রি এবং স্লো-মোশন রিপ্লে একসাথে চালু করা
        /// </summary>
        public void HandleUnifiedGoalEvent(FC27_RealisticMatchController.TeamSide scoringSide)
        {
            if (tacticsAndAudio != null)
            {
                tacticsAndAudio.TriggerGoalAtmosphere();
            }

            if (mobileHudAndReplay != null)
            {
                mobileHudAndReplay.TriggerGoalReplaySequence();
            }

            if (matchController != null)
            {
                matchController.OnGoalScored(scoringSide);
            }
        }

        /// <summary>
        /// ম্যাচ শেষ হলে টুর্নামেন্ট টেবিল, কয়েন রিওয়ার্ড এবং ডাটা সেভ একসাথে আপডেট করা
        /// </summary>
        public void HandleUnifiedMatchEnd(int userGoals, int botGoals)
        {
            bool isLegendary = matchController != null &&
                               matchController.botDifficulty == FC27_RealisticMatchController.AIDifficulty.Legendary;

            if (cardSystem != null)
            {
                cardSystem.GrantPostMatchRewards(userGoals, botGoals, isLegendary);
            }

            if (saveAndTournament != null)
            {
                saveAndTournament.RecordMatchAndSimulateRound(currentBotOpponentName, userGoals, botGoals);
            }
        }
    }
}
