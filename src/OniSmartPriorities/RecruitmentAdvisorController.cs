using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace OniSmartPriorities
{
    internal static class RecruitmentAdvisorController
    {
        private const string AdviceMarker = "\n\n<color=#78D6C6><b>Smart Priorities</b></color>";
        private static readonly Color NeededHereColor =
            new Color32(83, 205, 112, 255);
        private static readonly Color NeededElsewhereColor =
            new Color32(242, 193, 55, 255);
        private static readonly ConditionalWeakTable<LocText, OriginalTextColor>
            OriginalTextColors = new ConditionalWeakTable<LocText, OriginalTextColor>();
        private static readonly System.Reflection.FieldInfo AptitudeEntriesField =
            AccessTools.Field(typeof(CharacterContainer), "aptitudeEntries");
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

                    ApplyHighlights(container, item);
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
            var lines = new List<string>();
            if (advice.IsBestForTarget)
            {
                lines.Add($"★ Best pick for {target.WorldName}");
            }

            var otherWorlds = advice.SkillHighlights.Values
                .Where(highlight =>
                    highlight.Kind == RecruitmentHighlightKind.OtherWorld)
                .Select(highlight => highlight.WorldName)
                .Where(name => !string.IsNullOrEmpty(name))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            if (otherWorlds.Length > 0)
            {
                lines.Add("Yellow skills are scarcer on: "
                    + string.Join(", ", otherWorlds));
            }

            return lines.Count == 0
                ? string.Empty
                : AdviceMarker + "\n" + string.Join("\n", lines);
        }

        private static void ApplyHighlights(
            CharacterContainer container,
            RecruitmentAdvice advice)
        {
            var entries = AptitudeEntriesField?.GetValue(container)
                as List<GameObject>;
            if (entries == null)
            {
                return;
            }

            foreach (var label in entries
                .Where(entry => entry != null)
                .SelectMany(entry => entry.GetComponentsInChildren<LocText>(true))
                .Where(label => label != null))
            {
                // Prima se rimette i colori Klei, cussì un reroll no lascia falsi verdi.
                label.color = OriginalTextColors
                    .GetValue(label, item => new OriginalTextColor(item.color))
                    .Value;
            }

            foreach (var highlight in advice.SkillHighlights)
            {
                if (highlight.Value.Kind == RecruitmentHighlightKind.None)
                {
                    continue;
                }

                var group = Db.Get().SkillGroups.Get(highlight.Key);
                var entry = entries.FirstOrDefault(candidate => candidate != null
                    && candidate.GetComponentsInChildren<LocText>(true)
                        .Any(label => label != null && label.text == group?.Name));
                if (entry == null)
                {
                    continue;
                }

                var color = highlight.Value.Kind
                    == RecruitmentHighlightKind.OtherWorld
                    ? NeededElsewhereColor
                    : NeededHereColor;
                foreach (var label in entry.GetComponentsInChildren<LocText>(true))
                {
                    if (label != null)
                    {
                        // Nome interesse e valore skill ciapa el stesso colore.
                        label.color = color;
                    }
                }
            }
        }

        private sealed class OriginalTextColor
        {
            public OriginalTextColor(Color value)
            {
                Value = value;
            }

            public Color Value { get; }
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
