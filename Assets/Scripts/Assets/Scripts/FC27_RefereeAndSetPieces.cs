using System;
using System.Collections;
using UnityEngine;

namespace FC27.RulesAndSetPieces
{
    /// <summary>
    /// EA Sports FC 27 রেফারি ইঞ্জিন: ফাউল, হলুদ/লাল কার্ড, অফসাইড, ফ্রি-কিক, কর্নার
    /// এবং ম্যাচ ড্র হলে পেনাল্টি শুটআউট (Penalty Shootout) সিস্টেম।
    /// File Name: FC27_RefereeAndSetPieces.cs
    /// </summary>
    public class FC27_RefereeAndSetPieces : MonoBehaviour
    {
        public enum SetPieceType { None, FreeKick, PenaltyKick, CornerKick, GoalKick, ThrowIn }
        public enum CardType { None, YellowCard, RedCard }

        [Header("=== Pitch Boundaries (FIFA Standard) ===")]
        public float pitchHalfWidth = 34f;
        public float pitchHalfLength = 52f;
        public float penaltyBoxWidth = 20.16f;
        public float penaltyBoxDepth = 16.5f;

        [Header("=== Set Piece Spot Anchors ===")]
        public Transform homePenaltySpot;
        public Transform awayPenaltySpot;
        public Transform[] cornerFlags; // 0: TopLeft, 1: TopRight, 2: BottomLeft, 3: BottomRight

        [Header("=== Referee State ===")]
        public SetPieceType currentSetPiece = SetPieceType.None;
        public bool isPenaltyShootoutActive = false;
        private int homePenaltyScore = 0;
        private int awayPenaltyScore = 0;
        private int penaltyRound = 0;

        // ইভেন্ট ডেলিগেট (UI ও ম্যাচ কন্ট্রোলারে নোটিফিকেশন পাঠানোর জন্য)
        public event Action<SetPieceType, Vector3, bool> OnSetPieceAwarded; // Type, Position, IsHomeTeam
        public event Action<string, CardType> OnRefereeCardIssued;
        public event Action<int, int> OnPenaltyScoreUpdated;

        /// <summary>
        /// ১. ট্যাকল করার পর ফাউল এবং কার্ড (Yellow/Red) চেক করা
        /// </summary>
        public bool EvaluateTackleFoul(Vector3 tacklePos, bool isDefenderHomeTeam, bool hitBallFirst, float tackleForce)
        {
            if (hitBallFirst) return false; // ক্লিন ট্যাকল, কোনো ফাউল নয়

            // ফাউল নিশ্চিত হলে ফ্রি-কিক বা পেনাল্টি দেওয়া
            bool isInsidePenaltyBox = IsInsidePenaltyArea(tacklePos, isDefenderHomeTeam);
            SetPieceType awardedType = isInsidePenaltyBox ? SetPieceType.PenaltyKick : SetPieceType.FreeKick;

            Vector3 spotPos = isInsidePenaltyBox
                ? (isDefenderHomeTeam ? homePenaltySpot.position : awayPenaltySpot.position)
                : tacklePos;

            // ট্যাকলের তীব্রতা অনুযায়ী কার্ড নির্ধারণ
            CardType card = CardType.None;
            if (tackleForce > 14f || (isInsidePenaltyBox && tackleForce > 11f))
            {
                card = CardType.RedCard;
            }
            else if (tackleForce > 8.5f)
            {
                card = CardType.YellowCard;
            }

            if (card != CardType.None)
            {
                string teamLabel = isDefenderHomeTeam ? "YOU" : "BOT AI";
                OnRefereeCardIssued?.Invoke(teamLabel, card);
                Debug.Log($"[REFEREE] {card} issued to {teamLabel}!");
            }

            currentSetPiece = awardedType;
            OnSetPieceAwarded?.Invoke(awardedType, spotPos, !isDefenderHomeTeam);
            return true;
        }

        /// <summary>
        /// ২. বল মাঠের বাইরে গেলে থ্রো-ইন, কর্নার অথবা গোল-কিক নির্ধারণ করা
        /// </summary>
        public void CheckBallOutOfBounds(Vector3 ballPos, bool lastTouchWasHomeTeam)
        {
            if (currentSetPiece != SetPieceType.None) return;

            // সাইডলাইন অতিক্রম করলে -> Throw-In
            if (Mathf.Abs(ballPos.x) > pitchHalfWidth)
            {
                Vector3 throwPos = new Vector3(Mathf.Sign(ballPos.x) * pitchHalfWidth, 0.11f, ballPos.z);
                currentSetPiece = SetPieceType.ThrowIn;
                OnSetPieceAwarded?.Invoke(SetPieceType.ThrowIn, throwPos, !lastTouchWasHomeTeam);
            }
            // গোললাইন অতিক্রম করলে -> Corner Kick অথবা Goal Kick
            else if (Mathf.Abs(ballPos.z) > pitchHalfLength)
            {
                bool crossedAwayGoalLine = ballPos.z > pitchHalfLength;

                if (crossedAwayGoalLine && lastTouchWasHomeTeam)
                {
                    // ডিফেন্ডারদের গোল-কিক
                    Vector3 goalKickPos = new Vector3(0f, 0.11f, pitchHalfLength - 5.5f);
                    currentSetPiece = SetPieceType.GoalKick;
                    OnSetPieceAwarded?.Invoke(SetPieceType.GoalKick, goalKickPos, false);
                }
                else if (crossedAwayGoalLine && !lastTouchWasHomeTeam)
                {
                    // অ্যাটাকারদের কর্নার কিক
                    Vector3 cornerPos = ballPos.x < 0 ? cornerFlags[0].position : cornerFlags[1].position;
                    currentSetPiece = SetPieceType.CornerKick;
                    OnSetPieceAwarded?.Invoke(SetPieceType.CornerKick, cornerPos, true);
                }
                else if (!crossedAwayGoalLine && !lastTouchWasHomeTeam)
                {
                    Vector3 goalKickPos = new Vector3(0f, 0.11f, -pitchHalfLength + 5.5f);
                    currentSetPiece = SetPieceType.GoalKick;
                    OnSetPieceAwarded?.Invoke(SetPieceType.GoalKick, goalKickPos, true);
                }
                else
                {
                    Vector3 cornerPos = ballPos.x < 0 ? cornerFlags[2].position : cornerFlags[3].position;
                    currentSetPiece = SetPieceType.CornerKick;
                    OnSetPieceAwarded?.Invoke(SetPieceType.CornerKick, cornerPos, false);
                }
            }
        }

        /// <summary>
        /// ৩. রিয়েলিস্টিক অফসাইড (Offside) চেক
        /// </summary>
        public bool CheckOffside(Vector3 receiverPos, Vector3 passerPos, float secondLastDefenderZ, bool isAttackingTowardsPositiveZ)
        {
            if (isAttackingTowardsPositiveZ)
            {
                if (receiverPos.z <= 0f) return false; // নিজেদের অর্ধে অফসাইড হয় না
                return receiverPos.z > passerPos.z && receiverPos.z > secondLastDefenderZ;
            }
            else
            {
                if (receiverPos.z >= 0f) return false;
                return receiverPos.z < passerPos.z && receiverPos.z < secondLastDefenderZ;
            }
        }

        /// <summary>
        /// ৪. ম্যাচ ড্র হলে পেনাল্টি শুটআউট (Penalty Shootout) শুরু করা
        /// </summary>
        public void StartPenaltyShootout()
        {
            isPenaltyShootoutActive = true;
            homePenaltyScore = 0;
            awayPenaltyScore = 0;
            penaltyRound = 1;
            OnPenaltyScoreUpdated?.Invoke(homePenaltyScore, awayPenaltyScore);
            Debug.Log("[FC 27] PENALTY SHOOTOUT STARTED!");
        }

        public void RegisterPenaltyKickResult(bool isHomeShooter, bool isGoal)
        {
            if (!isPenaltyShootoutActive) return;

            if (isGoal)
            {
                if (isHomeShooter) homePenaltyScore++;
                else awayPenaltyScore++;
            }

            OnPenaltyScoreUpdated?.Invoke(homePenaltyScore, awayPenaltyScore);

            if (!isHomeShooter)
            {
                penaltyRound++;
                // ৫ রাউন্ড শেষে বিজয়ী নির্ধারণ (অথবা Sudden Death)
                if (penaltyRound > 5 && homePenaltyScore != awayPenaltyScore)
                {
                    isPenaltyShootoutActive = false;
                    string winner = homePenaltyScore > awayPenaltyScore ? "YOU WIN ON PENALTIES!" : "BOT AI WINS ON PENALTIES!";
                    Debug.Log($"[FC 27 SHOOTOUT END] {winner} ({homePenaltyScore} - {awayPenaltyScore})");
                }
            }
        }

        public void ClearSetPieceState()
        {
            currentSetPiece = SetPieceType.None;
        }

        private bool IsInsidePenaltyArea(Vector3 pos, bool isHomeBox)
        {
            bool withinX = Mathf.Abs(pos.x) <= (penaltyBoxWidth / 2f);
            if (!withinX) return false;

            if (isHomeBox)
                return pos.z <= (-pitchHalfLength + penaltyBoxDepth);
            else
                return pos.z >= (pitchHalfLength - penaltyBoxDepth);
        }
    }
}
