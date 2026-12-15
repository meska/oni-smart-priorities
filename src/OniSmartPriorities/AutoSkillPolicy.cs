#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace OniSmartPriorities
{
    /// <summary>
    /// Describes one ONI skill without coupling the planning policy to game assemblies.
    /// </summary>
    internal sealed class AutoSkillCandidate
    {
        public AutoSkillCandidate(
            string id,
            IReadOnlyCollection<string>? priorSkillIds,
            bool hasAptitude,
            bool canLearn,
            int moraleExpectation,
            int moraleBonus,
            int workSkillLevel)
        {
            Id = id;
            PriorSkillIds = priorSkillIds ?? Array.Empty<string>();
            HasAptitude = hasAptitude;
            CanLearn = canLearn;
            MoraleExpectation = moraleExpectation;
            MoraleBonus = moraleBonus;
            WorkSkillLevel = workSkillLevel;
        }

        public string Id { get; }

        public IReadOnlyCollection<string> PriorSkillIds { get; }

        public bool HasAptitude { get; }

        public bool CanLearn { get; }

        public int MoraleExpectation { get; }

        public int MoraleBonus { get; }

        public int WorkSkillLevel { get; }
    }

    /// <summary>
    /// A complete, immediately affordable route to one aptitude skill.
    /// </summary>
    internal sealed class AutoSkillPlan
    {
        public AutoSkillPlan(
            string targetSkillId,
            IReadOnlyList<string> skillIds)
        {
            TargetSkillId = targetSkillId;
            SkillIds = skillIds;
        }

        public string TargetSkillId { get; }

        public IReadOnlyList<string> SkillIds { get; }
    }

    /// <summary>
    /// Chooses a complete prerequisite path to an aptitude skill without creating morale debt.
    /// </summary>
    internal static class AutoSkillPolicy
    {
        public static AutoSkillPlan? ChoosePlan(
            IReadOnlyCollection<AutoSkillCandidate>? skills,
            ISet<string>? masteredSkillIds,
            int availableSkillPoints,
            float currentMorale,
            float currentExpectation)
        {
            if (skills == null
                || masteredSkillIds == null
                || availableSkillPoints <= 0)
            {
                return null;
            }

            var skillsById = skills
                .Where(skill => skill != null && !string.IsNullOrEmpty(skill.Id))
                .GroupBy(skill => skill.Id, StringComparer.Ordinal)
                .ToDictionary(
                    group => group.Key,
                    group => group.First(),
                    StringComparer.Ordinal);
            var plans = new List<(AutoSkillPlan Plan, int WorkSkillLevel)>();

            foreach (var target in skillsById.Values.Where(skill =>
                         skill.HasAptitude && !masteredSkillIds.Contains(skill.Id)))
            {
                var route = BuildRoute(target, skillsById, masteredSkillIds);
                if (route == null || route.Count == 0 || route.Count > availableSkillPoints)
                {
                    continue;
                }

                var projectedMorale = currentMorale + route.Sum(skill => skill.MoraleBonus);
                var projectedExpectation = currentExpectation
                    + route.Sum(skill => skill.MoraleExpectation);
                if (projectedExpectation > projectedMorale)
                {
                    continue;
                }

                plans.Add((
                    new AutoSkillPlan(
                        target.Id,
                        route.Select(skill => skill.Id).ToArray()),
                    target.WorkSkillLevel));
            }

            if (plans.Count == 0)
            {
                return null;
            }

            // Prima el percorso curto; scavo e scienza vinsi anca se costa un punto in più;
            // dopo, el mestiere dove el dupe rende de più.
            var shortest = plans.Min(candidate => candidate.Plan.SkillIds.Count);
            return plans
                .OrderByDescending(candidate =>
                    IsPreferred(candidate.Plan.TargetSkillId)
                        && candidate.Plan.SkillIds.Count <= shortest + PreferredExtraPoints)
                .ThenBy(candidate => candidate.Plan.SkillIds.Count)
                .ThenByDescending(candidate => candidate.WorkSkillLevel)
                .ThenBy(candidate => candidate.Plan.TargetSkillId, StringComparer.Ordinal)
                .Select(candidate => candidate.Plan)
                .First();
        }

        internal const int PreferredExtraPoints = 1;

        // Scavo (Mining*) e scienza (Researching*): i mestieri che sblocca la colonia.
        internal static bool IsPreferred(string skillId)
        {
            return skillId.StartsWith("Mining", StringComparison.Ordinal)
                || skillId.StartsWith("Researching", StringComparison.Ordinal);
        }

        private static IReadOnlyList<AutoSkillCandidate>? BuildRoute(
            AutoSkillCandidate target,
            IReadOnlyDictionary<string, AutoSkillCandidate> skillsById,
            ISet<string> masteredSkillIds)
        {
            var route = new List<AutoSkillCandidate>();
            var included = new HashSet<string>(StringComparer.Ordinal);
            var visiting = new HashSet<string>(StringComparer.Ordinal);

            return AddSkillAndPrerequisites(
                target,
                skillsById,
                masteredSkillIds,
                route,
                included,
                visiting)
                ? route
                : null;
        }

        private static bool AddSkillAndPrerequisites(
            AutoSkillCandidate skill,
            IReadOnlyDictionary<string, AutoSkillCandidate> skillsById,
            ISet<string> masteredSkillIds,
            ICollection<AutoSkillCandidate> route,
            ISet<string> included,
            ISet<string> visiting)
        {
            if (masteredSkillIds.Contains(skill.Id) || included.Contains(skill.Id))
            {
                return true;
            }

            if (!skill.CanLearn || !visiting.Add(skill.Id))
            {
                return false;
            }

            foreach (var priorSkillId in skill.PriorSkillIds)
            {
                if (masteredSkillIds.Contains(priorSkillId))
                {
                    continue;
                }

                if (!skillsById.TryGetValue(priorSkillId, out var priorSkill)
                    || !AddSkillAndPrerequisites(
                        priorSkill,
                        skillsById,
                        masteredSkillIds,
                        route,
                        included,
                        visiting))
                {
                    visiting.Remove(skill.Id);
                    return false;
                }
            }

            visiting.Remove(skill.Id);
            included.Add(skill.Id);
            route.Add(skill);
            return true;
        }
    }
}
