using System;
using System.Collections.Generic;
using UnityEngine;

namespace FC27.GameplaySystems
{
    /// <summary>
    /// EA Sports FC 27 স্টাইল ফর্মেশন, ট্যাকটিক্স, স্কিল মুভস (Rainbow Flick, Roulette, Stepover)
    /// এবং ডাইনামিক স্টেডিয়াম অ্যাটমোস্ফিয়ার ও কমেন্ট্রি ইঞ্জিন।
    /// GitHub Path: Assets/Scripts/FC27_TacticsAndAtmosphere.cs
    /// </summary>
    public class FC27_TacticsAndAtmosphere : MonoBehaviour
    {
        public enum FormationType
        {
            F_433_Attack,   // ৪-৩-৩ অ্যাটাকিং
            F_442_Flat,     // ৪-৪-২ ব্যালেন্সড
            F_4231_Narrow,  // ৪-২-৩-১ কন্ট্রোল
            F_532_UltraDef  // ৫-৩-২ কাউন্টার অ্যাটাক
        }

        public enum TeamMentality
        {
            UltraDefensive,
            Balanced,
            Attacking,
            AllOutAttack
        }

        public enum SkillMoveType
        {
            Stepover,
            BallRoll,
            Roulette360,
            RainbowFlick
        }

        [Header("=== Tactical Formation & Mentality ===")]
        public FormationType currentFormation = FormationType.F_433_Attack;
        public TeamMentality currentMentality = TeamMentality.Balanced;
        public List<Transform> formationAnchors = new List<Transform>(11);

        [Header("=== Stadium Commentary & Crowd Audio ===")]
        public AudioSource stadiumCrowdSource;
        public AudioSource commentarySource;
        public AudioSource sfxSource;

        [Header("=== Audio Clips (Assign in Inspector) ===")]
        public AudioClip crowdAmbienceLoop;
        public AudioClip crowdGoalRoarClip;
        public AudioClip crowdNearMissClip;
        public AudioClip ballKickHeavyClip;
        public AudioClip refereeWhistleClip;
        public List<AudioClip> goalCommentaryClips = new List<AudioClip>();
        public List<AudioClip> skillCommentaryClips = new List<AudioClip>();

        private float skillCooldown = 0f;

        private void Start()
        {
            StartStadiumAmbience();
            ApplyFormation(currentFormation);
        }

        private void Update()
        {
            if (skillCooldown > 0f)
            {
                skillCooldown -= Time.deltaTime;
            }

            // কীবোর্ড শর্টকাট দিয়ে রিয়েল-টাইম ফর্মেশন ও স্কিল মুভ টেস্ট
            if (Input.GetKeyDown(KeyCode.Alpha1)) ApplyFormation(FormationType.F_433_Attack);
            if (Input.GetKeyDown(KeyCode.Alpha2)) ApplyFormation(FormationType.F_442_Flat);
            if (Input.GetKeyDown(KeyCode.Alpha3)) ApplyFormation(FormationType.F_4231_Narrow);
        }

        /// <summary>
        /// ১. ডাইনামিক ফর্মেশন পজিশনিং (মাঠের ভেতরে প্লেয়ারদের অটোমেটিক পজিশন বদলানো)
        /// </summary>
        public void ApplyFormation(FormationType newFormation)
        {
            currentFormation = newFormation;
            Vector3[] coords = GetFormationCoordinates(newFormation);

            for (int i = 0; i < Mathf.Min(formationAnchors.Count, coords.Length); i++)
            {
                if (formationAnchors[i] != null)
                {
                    formationAnchors[i].localPosition = coords[i];
                }
            }

            Debug.Log($"[FC 27 TACTICS] Formation switched to: {newFormation}");
        }

        private Vector3[] GetFormationCoordinates(FormationType formation)
        {
            // স্ট্যান্ডার্ড ফিফা পিচ কোঅর্ডিনেট (Z = 0 সেন্টার লাইন, Z = -48 হোম গোল)
            switch (formation)
            {
                case FormationType.F_442_Flat:
                    return new Vector3[] {
                        new Vector3(0, 0, -48),                                      // GK
                        new Vector3(-22, 0, -32), new Vector3(-8, 0, -35),           // LB, LCB
                        new Vector3(8, 0, -35),   new Vector3(22, 0, -32),           // RCB, RB
                        new Vector3(-24, 0, -12), new Vector3(-8, 0, -15),           // LM, LCM
                        new Vector3(8, 0, -15),   new Vector3(24, 0, -12),           // RCM, RM
                        new Vector3(-7, 0, 5),    new Vector3(7, 0, 5)               // LS, RS
                    };

                case FormationType.F_4231_Narrow:
                    return new Vector3[] {
                        new Vector3(0, 0, -48),                                      // GK
                        new Vector3(-22, 0, -34), new Vector3(-8, 0, -36),           // LB, LCB
                        new Vector3(8, 0, -36),   new Vector3(22, 0, -34),           // RCB, RB
                        new Vector3(-8, 0, -22),  new Vector3(8, 0, -22),            // LDM, RDM
                        new Vector3(-16, 0, -8),  new Vector3(0, 0, -6), new Vector3(16, 0, -8), // LAM, CAM, RAM
                        new Vector3(0, 0, 8)                                         // ST
                    };

                default: // F_433_Attack
                    return new Vector3[] {
                        new Vector3(0, 0, -48),                                      // GK
                        new Vector3(-22, 0, -33), new Vector3(-8, 0, -35),           // LB, LCB
                        new Vector3(8, 0, -35),   new Vector3(22, 0, -33),           // RCB, RB
                        new Vector3(0, 0, -20),   new Vector3(-12, 0, -12), new Vector3(12, 0, -12), // CDM, LCM, RCM
                        new Vector3(-21, 0, 4),   new Vector3(0, 0, 9),    new Vector3(21, 0, 4)    // LW, ST, RW
                    };
            }
        }

        /// <summary>
        /// ২. FC 27 স্কিল মুভস (Rainbow Flick, 360 Roulette, Stepover)
        /// </summary>
        public bool ExecuteSkillMove(Transform playerTransform, Animator playerAnimator, Rigidbody ballRb, SkillMoveType skill)
        {
            if (skillCooldown > 0f || playerTransform == null || ballRb == null) return false;

            skillCooldown = 1.15f;

            switch (skill)
            {
                case SkillMoveType.RainbowFlick:
                    if (playerAnimator != null) playerAnimator.SetTrigger("Skill_Rainbow");
                    // বল প্লেয়ারের মাথার ওপর দিয়ে সামনে ফ্লিক করবে
                    ballRb.velocity = (playerTransform.forward * 7.5f) + (Vector3.up * 6.8f);
                    PlayRandomCommentary(skillCommentaryClips);
                    break;

                case SkillMoveType.Roulette360:
                    if (playerAnimator != null) playerAnimator.SetTrigger("Skill_Roulette");
                    ballRb.velocity = playerTransform.forward * 6.5f;
                    break;

                case SkillMoveType.Stepover:
                    if (playerAnimator != null) playerAnimator.SetTrigger("Skill_Stepover");
                    ballRb.velocity = (playerTransform.forward + playerTransform.right * 0.45f).normalized * 6.2f;
                    break;

                case SkillMoveType.BallRoll:
                    if (playerAnimator != null) playerAnimator.SetTrigger("Skill_BallRoll");
                    ballRb.velocity = playerTransform.right * 5.0f;
                    break;
            }

            return true;
        }

        /// <summary>
        /// ৩. রিয়েলিস্টিক স্টেডিয়াম ক্রাউড ও কমেন্ট্রি ট্রিগার সিস্টেম
        /// </summary>
        public void StartStadiumAmbience()
        {
            if (stadiumCrowdSource != null && crowdAmbienceLoop != null)
            {
                stadiumCrowdSource.clip = crowdAmbienceLoop;
                stadiumCrowdSource.loop = true;
                stadiumCrowdSource.volume = 0.45f;
                stadiumCrowdSource.Play();
            }
        }

        public void TriggerGoalAtmosphere()
        {
            if (sfxSource != null && refereeWhistleClip != null)
            {
                sfxSource.PlayOneShot(refereeWhistleClip, 0.85f);
            }

            if (stadiumCrowdSource != null && crowdGoalRoarClip != null)
            {
                stadiumCrowdSource.PlayOneShot(crowdGoalRoarClip, 1.0f);
            }

            PlayRandomCommentary(goalCommentaryClips);
        }

        public void TriggerKickSound(float powerNormalized)
        {
            if (sfxSource != null && ballKickHeavyClip != null)
            {
                sfxSource.pitch = Mathf.Lerp(0.92f, 1.12f, powerNormalized);
                sfxSource.PlayOneShot(ballKickHeavyClip, Mathf.Clamp(powerNormalized, 0.35f, 1.0f));
            }
        }

        private void PlayRandomCommentary(List<AudioClip> clips)
        {
            if (commentarySource == null || clips == null || clips.Count == 0) return;
            if (commentarySource.isPlaying) return;

            AudioClip chosen = clips[UnityEngine.Random.Range(0, clips.Count)];
            commentarySource.PlayOneShot(chosen, 1.0f);
        }
    }
}
