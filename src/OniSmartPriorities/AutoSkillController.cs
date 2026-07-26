using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OniSmartPriorities
{
    /// <summary>
    /// Adapts live ONI duplicants and skills to the deterministic planning policy.
    /// </summary>
    internal static class AutoSkillController
    {
        public static void TryLearnForColony(
            IEnumerable<MinionIdentity> identities,
            SmartPrioritiesConfig config)
        {
            if (config == null || !config.AutoLearnInterestSkills || identities == null)
            {
                return;
            }

            foreach (var identity in identities.Where(IsAlive))
            {
                try
                {
                    LearnAvailablePaths(identity);
                }
                catch (Exception exception)
                {
                    // Un dupe storto no ga da fermar l'automazion de tuta la colonia.
                    Debug.LogError(
                        $"[Smart Priorities] Auto-learn failed for "
                        + $"{identity.GetProperName()}: {exception}");
                }
            }
        }

        private static void LearnAvailablePaths(MinionIdentity identity)
        {
            var resume = identity.GetComponent<MinionResume>();
            var consumer = identity.GetComponent<ChoreConsumer>();
            if (resume == null || consumer == null || resume.AvailableSkillpoints <= 0)
            {
                return;
            }

            var learnedSkillIds = new List<string>();
            while (resume.AvailableSkillpoints > 0)
            {
                var plan = CreatePlan(identity, resume, consumer);
                if (plan == null || plan.SkillIds.Count == 0)
                {
                    break;
                }

                foreach (var skillId in plan.SkillIds)
                {
                    var skill = Db.Get().Skills.Get(skillId);
                    if (skill == null
                        || resume.HasMasteredSkill(skillId)
                        || resume.HasBeenGrantedSkill(skill)
                        || resume.AvailableSkillpoints <= 0
                        || !resume.IsAbleToLearnSkill(skillId)
                        || !resume.HasMasteredDirectlyRequiredSkillsForSkill(skill))
                    {
                        // Se ONI cambia stato tra piano e applicazion, se fermemo subito.
                        return;
                    }

                    resume.MasterSkill(skillId);
                    learnedSkillIds.Add(skillId);
                }
            }

            if (learnedSkillIds.Count > 0)
            {
                Debug.Log(
                    $"[Smart Priorities] {identity.GetProperName()} auto-learned: "
                    + string.Join(", ", learnedSkillIds));
            }
        }

        private static AutoSkillPlan CreatePlan(
            MinionIdentity identity,
            MinionResume resume,
            ChoreConsumer consumer)
        {
            var skills = Db.Get().Skills.resources;
            var duplicantModel = Db.Get().Personalities
                .Get(identity.personalityResourceId)
                .model;
            var masteredSkillIds = new HashSet<string>(
                skills
                    .Where(skill => resume.HasMasteredSkill(skill.Id)
                        || resume.HasBeenGrantedSkill(skill))
                    .Select(skill => skill.Id),
                StringComparer.Ordinal);
            var candidates = skills
                .Where(skill => skill != null && !skill.deprecated)
                .Select(skill => CreateCandidate(
                    skill,
                    resume,
                    consumer,
                    duplicantModel))
                .ToArray();
            var morale = Db.Get().Attributes.QualityOfLife
                .Lookup(resume)
                .GetTotalValue();
            var expectation = Db.Get().Attributes.QualityOfLifeExpectation
                .Lookup(resume)
                .GetTotalValue();

            return AutoSkillPolicy.ChoosePlan(
                candidates,
                masteredSkillIds,
                resume.AvailableSkillpoints,
                morale,
                expectation);
        }

        private static AutoSkillCandidate CreateCandidate(
            Database.Skill skill,
            MinionResume resume,
            ChoreConsumer consumer,
            Tag duplicantModel)
        {
            var aptitudeBonus = 0;
            if (resume.AptitudeBySkillGroup.TryGetValue(
                    new HashedString(skill.skillGroup),
                    out var aptitude))
            {
                // ONI tronca allo stesso modo in MinionResume.UpdateMorale().
                aptitudeBonus = (int)aptitude;
            }

            return new AutoSkillCandidate(
                skill.Id,
                skill.priorSkills,
                resume.HasSkillAptitude(skill),
                IsAvailableForModel(skill, duplicantModel)
                    && resume.IsAbleToLearnSkill(skill.Id),
                skill.GetMoraleExpectation(),
                aptitudeBonus,
                GetWorkSkillLevel(skill, consumer));
        }

        private static bool IsAvailableForModel(
            Database.Skill skill,
            Tag duplicantModel)
        {
            return string.IsNullOrEmpty(skill.requiredDuplicantModel)
                || (Tag)skill.requiredDuplicantModel == duplicantModel;
        }

        private static int GetWorkSkillLevel(
            Database.Skill skill,
            ChoreConsumer consumer)
        {
            var skillGroup = Db.Get().SkillGroups.Get(skill.skillGroup);
            if (skillGroup == null || string.IsNullOrEmpty(skillGroup.choreGroupID))
            {
                return 0;
            }

            var choreGroup = Db.Get().ChoreGroups.resources.FirstOrDefault(
                candidate => candidate.Id == skillGroup.choreGroupID);
            return choreGroup == null
                ? 0
                : consumer.GetAssociatedSkillLevel(choreGroup);
        }

        private static bool IsAlive(MinionIdentity identity)
        {
            return identity != null && !identity.HasTag(GameTags.Dead);
        }
    }
}
