using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace OniSmartPriorities
{
    internal static class RecruitmentAdvisorController
    {
        private const string AdviceMarker = "\n\n<color=#78D6C6><b>Smart Priorities</b></color>";
        private static readonly System.Reflection.FieldInfo ContainersField =
            AccessTools.Field(typeof(CharacterContainer), "containers");
        private static readonly System.Reflection.FieldInfo ControllerField =
            AccessTools.Field(typeof(CharacterContainer), "controller");
        private static readonly System.Reflection.FieldInfo DescriptionField =
            AccessTools.Field(typeof(CharacterContainer), "description");
        private static bool hasLoggedFailure;

        public static void Refresh()
        {
            try
            {
                var screen = ImmigrantScreen.instance;
                var telepad = screen?.Telepad;
                var containers = ContainersField?.GetValue(null)
                    as List<CharacterContainer>;
                if (telepad == null || containers == null || Db.Get() == null)
                {
                    return;
                }

                var targetWorldId = ClusterUtil.GetMyWorldId(telepad);
                var visibleCandidates = containers
                    .Where(container => container != null
                        && ReferenceEquals(
                            ControllerField?.GetValue(container),
                            screen)
                        && container.Stats != null
                        && container.Stats.skillAptitudes != null)
                    .ToArray();
                var worlds = BuildWorlds(targetWorldId);
                var candidates = visibleCandidates
                    .Select((container, index) => new RecruitmentCandidate(
                        index.ToString(),
                        container.Stats.skillAptitudes.Keys
                            .Where(group => group != null)
                            .Select(group => group.Id)
                            .ToArray()))
                    .ToArray();
                var advice = RecruitmentAdvisorPolicy.Evaluate(
                    candidates,
                    worlds,
                    targetWorldId);

                for (var index = 0; index < visibleCandidates.Length; index++)
                {
                    var container = visibleCandidates[index];
                    var label = DescriptionField?.GetValue(container) as LocText;
                    if (label == null)
                    {
                        continue;
                    }

                    var baseDescription = StripAdvice(label.text);
                    if (!advice.TryGetValue(index.ToString(), out var item))
                    {
                        label.text = baseDescription;
                        continue;
                    }

                    label.text = baseDescription + FormatAdvice(item);
                }
            }
            catch (Exception exception)
            {
                // Se Klei cambia la UI, el pod continua a funsionar senza consigli.
                if (!hasLoggedFailure)
                {
                    hasLoggedFailure = true;
                    Debug.LogError(
                        $"[Smart Priorities] Recruitment advice failed: {exception}");
                }
            }
        }

        private static IReadOnlyCollection<RecruitmentWorld> BuildWorlds(
            int targetWorldId)
        {
            var manager = ClusterManager.Instance;
            if (manager == null)
            {
                return Array.Empty<RecruitmentWorld>();
            }

            var worlds = new List<RecruitmentWorld>();
            foreach (var world in manager.WorldContainers)
            {
                if (world == null || world.IsModuleInterior
                    || (!world.IsDiscovered && world.id != targetWorldId))
                {
                    continue;
                }

                var identities = Components.LiveMinionIdentities
                    .GetWorldItems(world.id, false)
                    .Where(identity => identity != null
                        && !identity.HasTag(GameTags.Dead))
                    .ToArray();
                if (identities.Length == 0 && world.id != targetWorldId)
                {
                    continue;
                }

                worlds.Add(new RecruitmentWorld(
                    world.id,
                    GetWorldName(world),
                    identities.Length,
                    CountSkillCoverage(identities)));
            }

            return worlds;
        }

        private static IReadOnlyDictionary<string, int> CountSkillCoverage(
            IEnumerable<MinionIdentity> identities)
        {
            var coverage = new Dictionary<string, int>(StringComparer.Ordinal);
            var allSkills = Db.Get().Skills.resources;
            foreach (var identity in identities)
            {
                var resume = identity.GetComponent<MinionResume>();
                if (resume == null)
                {
                    continue;
                }

                var coveredGroups = new HashSet<string>(StringComparer.Ordinal);
                if (resume.AptitudeBySkillGroup != null)
                {
                    foreach (var group in Db.Get().SkillGroups.resources)
                    {
                        if (group != null
                            && resume.AptitudeBySkillGroup.TryGetValue(
                                new HashedString(group.Id),
                                out var aptitude)
                            && aptitude > 0f)
                        {
                            coveredGroups.Add(group.Id);
                        }
                    }
                }

                foreach (var skill in allSkills)
                {
                    if (skill != null
                        && !string.IsNullOrEmpty(skill.skillGroup)
                        && (resume.HasMasteredSkill(skill.Id)
                            || resume.HasBeenGrantedSkill(skill)))
                    {
                        coveredGroups.Add(skill.skillGroup);
                    }
                }

                foreach (var groupId in coveredGroups)
                {
                    coverage[groupId] = coverage.TryGetValue(
                        groupId,
                        out var count)
                        ? count + 1
                        : 1;
                }
            }

            return coverage;
        }

        private static string FormatAdvice(RecruitmentAdvice advice)
        {
            var target = advice.TargetWorld;
            var prefix = advice.IsBestForTarget ? "★ Best pick" : "Target fit";
            var targetSkills = FormatSkills(
                target,
                target.MissingSkillGroupIds.Count > 0
                    ? target.MissingSkillGroupIds
                    : target.ScarceSkillGroupIds);
            var reason = target.MissingSkillGroupIds.Count > 0
                ? "missing"
                : "least covered";
            var text = AdviceMarker
                + $"\n{prefix} for {target.WorldName} "
                + $"({target.Population} dupes): {targetSkills} ({reason})";

            var bestWorld = advice.BestWorld;
            if (bestWorld.WorldId != target.WorldId
                && bestWorld.MissingSkillGroupIds.Count > 0)
            {
                text += $"\nAlso needed on {bestWorld.WorldName}: "
                    + FormatSkills(bestWorld, bestWorld.MissingSkillGroupIds);
            }

            return text;
        }

        private static string FormatSkills(
            RecruitmentWorldMatch world,
            IEnumerable<string> groupIds)
        {
            var names = groupIds
                .Take(3)
                .Select(groupId => new
                {
                    Group = Db.Get().SkillGroups.Get(groupId),
                    Count = world.SkillCoverage.TryGetValue(
                        groupId,
                        out var count)
                        ? count
                        : 0
                })
                .Where(item => item.Group != null)
                .Select(item => $"{item.Group.Name} ({item.Count})")
                .ToArray();
            return names.Length > 0 ? string.Join(", ", names) : "general support";
        }

        private static string GetWorldName(WorldContainer world)
        {
            if (!string.IsNullOrWhiteSpace(world.overrideName))
            {
                return world.overrideName;
            }

            return string.IsNullOrWhiteSpace(world.worldName)
                ? $"World {world.id + 1}"
                : world.worldName;
        }

        private static string StripAdvice(string text)
        {
            var safeText = text ?? string.Empty;
            var markerIndex = safeText.IndexOf(
                AdviceMarker,
                StringComparison.Ordinal);
            return markerIndex < 0 ? safeText : safeText.Substring(0, markerIndex);
        }
    }
}
