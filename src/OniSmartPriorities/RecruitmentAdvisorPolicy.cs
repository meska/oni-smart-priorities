using System;
using System.Collections.Generic;
using System.Linq;

namespace OniSmartPriorities
{
    internal sealed class RecruitmentWorld
    {
        public RecruitmentWorld(
            int id,
            string name,
            int population,
            IReadOnlyDictionary<string, int> skillCoverage)
        {
            Id = id;
            Name = name ?? string.Empty;
            Population = population;
            SkillCoverage = skillCoverage
                ?? new Dictionary<string, int>(StringComparer.Ordinal);
        }

        public int Id { get; }

        public string Name { get; }

        public int Population { get; }

        public IReadOnlyDictionary<string, int> SkillCoverage { get; }
    }

    internal sealed class RecruitmentCandidate
    {
        public RecruitmentCandidate(
            string id,
            IReadOnlyCollection<string> aptitudeSkillGroupIds)
        {
            Id = id ?? string.Empty;
            AptitudeSkillGroupIds = aptitudeSkillGroupIds
                ?? Array.Empty<string>();
        }

        public string Id { get; }

        public IReadOnlyCollection<string> AptitudeSkillGroupIds { get; }
    }

    internal sealed class RecruitmentWorldMatch
    {
        public RecruitmentWorldMatch(
            int worldId,
            string worldName,
            int population,
            IReadOnlyDictionary<string, int> skillCoverage,
            IReadOnlyList<string> missingSkillGroupIds,
            IReadOnlyList<string> scarceSkillGroupIds,
            int missingScore,
            int scarcityScore)
        {
            WorldId = worldId;
            WorldName = worldName;
            Population = population;
            SkillCoverage = skillCoverage;
            MissingSkillGroupIds = missingSkillGroupIds;
            ScarceSkillGroupIds = scarceSkillGroupIds;
            MissingScore = missingScore;
            ScarcityScore = scarcityScore;
        }

        public int WorldId { get; }

        public string WorldName { get; }

        public int Population { get; }

        public IReadOnlyDictionary<string, int> SkillCoverage { get; }

        public IReadOnlyList<string> MissingSkillGroupIds { get; }

        public IReadOnlyList<string> ScarceSkillGroupIds { get; }

        public int MissingScore { get; }

        public int ScarcityScore { get; }
    }

    internal sealed class RecruitmentAdvice
    {
        public RecruitmentAdvice(
            string candidateId,
            RecruitmentWorldMatch targetWorld,
            RecruitmentWorldMatch bestWorld,
            bool isBestForTarget,
            IReadOnlyDictionary<string, RecruitmentSkillHighlight> skillHighlights)
        {
            CandidateId = candidateId;
            TargetWorld = targetWorld;
            BestWorld = bestWorld;
            IsBestForTarget = isBestForTarget;
            SkillHighlights = skillHighlights;
        }

        public string CandidateId { get; }

        public RecruitmentWorldMatch TargetWorld { get; }

        public RecruitmentWorldMatch BestWorld { get; }

        public bool IsBestForTarget { get; }

        public IReadOnlyDictionary<string, RecruitmentSkillHighlight>
            SkillHighlights
        { get; }
    }

    internal enum RecruitmentHighlightKind
    {
        None,
        TargetWorld,
        OtherWorld
    }

    internal sealed class RecruitmentSkillHighlight
    {
        public RecruitmentSkillHighlight(
            RecruitmentHighlightKind kind,
            string worldName)
        {
            Kind = kind;
            WorldName = worldName ?? string.Empty;
        }

        public RecruitmentHighlightKind Kind { get; }

        public string WorldName { get; }
    }

    internal static class RecruitmentAdvisorPolicy
    {
        public static IReadOnlyDictionary<string, RecruitmentAdvice> Evaluate(
            IReadOnlyCollection<RecruitmentCandidate> candidates,
            IReadOnlyCollection<RecruitmentWorld> worlds,
            int targetWorldId)
        {
            if (candidates == null || candidates.Count == 0
                || worlds == null || worlds.Count == 0)
            {
                return new Dictionary<string, RecruitmentAdvice>(
                    StringComparer.Ordinal);
            }

            var targetWorld = worlds.FirstOrDefault(
                world => world.Id == targetWorldId);
            if (targetWorld == null)
            {
                return new Dictionary<string, RecruitmentAdvice>(
                    StringComparer.Ordinal);
            }

            var matchesByCandidate = candidates
                .Where(candidate => candidate != null
                    && !string.IsNullOrEmpty(candidate.Id)
                    && candidate.AptitudeSkillGroupIds.Any(
                        skillId => !string.IsNullOrEmpty(skillId)))
                .ToDictionary(
                    candidate => candidate.Id,
                    candidate => worlds
                        .Select(world => Match(candidate, world))
                        .ToArray(),
                    StringComparer.Ordinal);
            if (matchesByCandidate.Count == 0)
            {
                return new Dictionary<string, RecruitmentAdvice>(
                    StringComparer.Ordinal);
            }

            var bestCandidateId = matchesByCandidate
                .Select(pair => new
                {
                    CandidateId = pair.Key,
                    Match = pair.Value.First(match => match.WorldId == targetWorldId)
                })
                .OrderByDescending(candidate => candidate.Match.MissingScore)
                .ThenByDescending(candidate => candidate.Match.ScarcityScore)
                .ThenBy(candidate => candidate.CandidateId, StringComparer.Ordinal)
                .First()
                .CandidateId;
            var offeredSkillIds = candidates
                .SelectMany(candidate => candidate.AptitudeSkillGroupIds)
                .Where(skillId => !string.IsNullOrEmpty(skillId))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            var leastTargetCoverage = offeredSkillIds
                .Select(skillId => GetCoverage(targetWorld, skillId))
                .DefaultIfEmpty(0)
                .Min();

            return matchesByCandidate.ToDictionary(
                pair => pair.Key,
                pair =>
                {
                    var targetMatch = pair.Value.First(
                        match => match.WorldId == targetWorldId);
                    var bestWorldMatch = pair.Value
                        .OrderByDescending(match => match.MissingScore)
                        .ThenByDescending(match => match.ScarcityScore)
                        // A parità, el portale cliccà resta el riferimento più utile.
                        .ThenByDescending(match => match.WorldId == targetWorldId)
                        .ThenBy(match => match.WorldName, StringComparer.Ordinal)
                        .First();
                    return new RecruitmentAdvice(
                        pair.Key,
                        targetMatch,
                        bestWorldMatch,
                        pair.Key == bestCandidateId,
                        BuildHighlights(
                            pair.Value,
                            targetWorldId,
                            leastTargetCoverage));
                },
                StringComparer.Ordinal);
        }

        private static IReadOnlyDictionary<string, RecruitmentSkillHighlight>
            BuildHighlights(
                IReadOnlyCollection<RecruitmentWorldMatch> matches,
                int targetWorldId,
                int leastTargetCoverage)
        {
            var target = matches.First(match => match.WorldId == targetWorldId);
            return target.ScarceSkillGroupIds.ToDictionary(
                skillId => skillId,
                skillId =>
                {
                    var targetCoverage = GetCoverage(target, skillId);
                    // Se xe rara sul portale cliccà, el verde vien sempre prima.
                    if (targetCoverage == leastTargetCoverage)
                    {
                        return new RecruitmentSkillHighlight(
                            RecruitmentHighlightKind.TargetWorld,
                            target.WorldName);
                    }

                    var betterWorld = matches
                        .Where(match => match.WorldId != targetWorldId
                            && GetCoverage(match, skillId) < targetCoverage)
                        .OrderBy(match => GetCoverage(match, skillId))
                        .ThenBy(match => match.WorldName, StringComparer.Ordinal)
                        .FirstOrDefault();
                    if (betterWorld != null)
                    {
                        return new RecruitmentSkillHighlight(
                            RecruitmentHighlightKind.OtherWorld,
                            betterWorld.WorldName);
                    }

                    return new RecruitmentSkillHighlight(
                        RecruitmentHighlightKind.None,
                        target.WorldName);
                },
                StringComparer.Ordinal);
        }

        private static int GetCoverage(RecruitmentWorld world, string skillId)
        {
            return world.SkillCoverage.TryGetValue(skillId, out var count)
                ? Math.Max(0, count)
                : 0;
        }

        private static int GetCoverage(
            RecruitmentWorldMatch world,
            string skillId)
        {
            return world.SkillCoverage.TryGetValue(skillId, out var count)
                ? Math.Max(0, count)
                : 0;
        }

        private static RecruitmentWorldMatch Match(
            RecruitmentCandidate candidate,
            RecruitmentWorld world)
        {
            var distinctSkills = candidate.AptitudeSkillGroupIds
                .Where(skillId => !string.IsNullOrEmpty(skillId))
                .Distinct(StringComparer.Ordinal)
                .Select(skillId => new
                {
                    Id = skillId,
                    Coverage = world.SkillCoverage.TryGetValue(
                        skillId,
                        out var count)
                        ? Math.Max(0, count)
                        : 0
                })
                .OrderBy(skill => skill.Coverage)
                .ThenBy(skill => skill.Id, StringComparer.Ordinal)
                .ToArray();
            var missingSkills = distinctSkills
                .Where(skill => skill.Coverage == 0)
                .Select(skill => skill.Id)
                .ToArray();
            var scarceSkills = distinctSkills
                .Select(skill => skill.Id)
                .ToArray();

            // I mancanti pesa forte; dopo conta quanto xe rara ogni competenza.
            var missingScore = missingSkills.Length;
            var scarcityScore = distinctSkills.Sum(
                skill => 1000 / (skill.Coverage + 1));
            return new RecruitmentWorldMatch(
                world.Id,
                world.Name,
                world.Population,
                world.SkillCoverage,
                missingSkills,
                scarceSkills,
                missingScore,
                scarcityScore);
        }
    }
}
