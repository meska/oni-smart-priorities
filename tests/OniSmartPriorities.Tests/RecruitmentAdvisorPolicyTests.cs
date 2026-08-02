using System;
using System.Collections.Generic;
using Xunit;

namespace OniSmartPriorities.Tests
{
    public sealed class RecruitmentAdvisorPolicyTests
    {
        [Fact]
        public void RecommendsCandidateCoveringMostMissingSkillsOnClickedWorld()
        {
            var advice = Evaluate(
                candidates: new[]
                {
                    Candidate("Ada", "Cooking", "Ranching"),
                    Candidate("Nikola", "Research")
                },
                worlds: new[]
                {
                    World(1, "Terra", ("Research", 1))
                },
                targetWorldId: 1);

            Assert.True(advice["Ada"].IsBestForTarget);
            Assert.False(advice["Nikola"].IsBestForTarget);
            Assert.Equal(
                new[] { "Cooking", "Ranching" },
                advice["Ada"].TargetWorld.MissingSkillGroupIds);
        }

        [Fact]
        public void ClickedPortalControlsThePrimaryRecommendation()
        {
            var advice = Evaluate(
                candidates: new[]
                {
                    Candidate("Cook", "Cooking"),
                    Candidate("Builder", "Building")
                },
                worlds: new[]
                {
                    World(1, "Terra", ("Cooking", 0), ("Building", 2)),
                    World(2, "Ceres", ("Cooking", 3), ("Building", 0))
                },
                targetWorldId: 2);

            Assert.True(advice["Builder"].IsBestForTarget);
            Assert.False(advice["Cook"].IsBestForTarget);
            Assert.Equal("Terra", advice["Cook"].BestWorld.WorldName);
        }

        [Fact]
        public void ReportsAnotherWorldWhenCandidateFillsItsMissingSkill()
        {
            var advice = Evaluate(
                candidates: new[]
                {
                    Candidate("Farmer", "Farming")
                },
                worlds: new[]
                {
                    World(1, "Terra", ("Farming", 2)),
                    World(2, "Ceres", ("Farming", 0))
                },
                targetWorldId: 1);

            Assert.Equal("Terra", advice["Farmer"].TargetWorld.WorldName);
            Assert.Equal("Ceres", advice["Farmer"].BestWorld.WorldName);
            Assert.Equal(
                new[] { "Farming" },
                advice["Farmer"].BestWorld.MissingSkillGroupIds);
        }

        [Fact]
        public void FallsBackToLeastCoveredAptitudeWhenNothingIsMissing()
        {
            var advice = Evaluate(
                candidates: new[]
                {
                    Candidate("Operator", "Operating", "Supplying")
                },
                worlds: new[]
                {
                    World(1, "Terra", ("Operating", 3), ("Supplying", 1))
                },
                targetWorldId: 1);

            Assert.Empty(advice["Operator"].TargetWorld.MissingSkillGroupIds);
            Assert.Equal(
                new[] { "Supplying", "Operating" },
                advice["Operator"].TargetWorld.ScarceSkillGroupIds);
        }

        [Fact]
        public void ReturnsNoAdviceWhenClickedWorldIsUnavailable()
        {
            var advice = Evaluate(
                candidates: new[] { Candidate("Ada", "Cooking") },
                worlds: new[] { World(1, "Terra") },
                targetWorldId: 9);

            Assert.Empty(advice);
        }

        [Fact]
        public void OmitsCandidateWithoutWorkAptitudes()
        {
            var advice = Evaluate(
                candidates: new[] { Candidate("Care package") },
                worlds: new[] { World(1, "Terra") },
                targetWorldId: 1);

            Assert.Empty(advice);
        }

        [Fact]
        public void HighlightsLeastCoveredSkillGreenOnClickedWorld()
        {
            var advice = Evaluate(
                candidates: new[]
                {
                    Candidate("Cook", "Cooking"),
                    Candidate("Builder", "Building")
                },
                worlds: new[]
                {
                    World(1, "Terra", ("Cooking", 0), ("Building", 3))
                },
                targetWorldId: 1);

            Assert.Equal(
                RecruitmentHighlightKind.TargetWorld,
                advice["Cook"].SkillHighlights["Cooking"].Kind);
            Assert.Equal(
                RecruitmentHighlightKind.None,
                advice["Builder"].SkillHighlights["Building"].Kind);
        }

        [Fact]
        public void HighlightsSkillYellowWhenAnotherWorldNeedsItMore()
        {
            var advice = Evaluate(
                candidates: new[]
                {
                    Candidate("Cook", "Cooking"),
                    Candidate("Builder", "Building")
                },
                worlds: new[]
                {
                    World(1, "Terra", ("Cooking", 2), ("Building", 0)),
                    World(2, "Ceres", ("Cooking", 0), ("Building", 4))
                },
                targetWorldId: 1);

            var cooking = advice["Cook"].SkillHighlights["Cooking"];
            Assert.Equal(RecruitmentHighlightKind.OtherWorld, cooking.Kind);
            Assert.Equal("Ceres", cooking.WorldName);
        }

        [Fact]
        public void KeepsScarceSkillGreenWhenClickedWorldIsNotTheFirstWorld()
        {
            var advice = Evaluate(
                candidates: new[]
                {
                    Candidate("Cook", "Cooking"),
                    Candidate("Builder", "Building")
                },
                worlds: new[]
                {
                    World(1, "Terra", ("Cooking", 0), ("Building", 3)),
                    World(2, "Ceres", ("Cooking", 1), ("Building", 4))
                },
                targetWorldId: 2);

            var cooking = advice["Cook"].SkillHighlights["Cooking"];
            Assert.Equal(RecruitmentHighlightKind.TargetWorld, cooking.Kind);
            Assert.Equal("Ceres", cooking.WorldName);
        }

        private static IReadOnlyDictionary<string, RecruitmentAdvice> Evaluate(
            IReadOnlyCollection<RecruitmentCandidate> candidates,
            IReadOnlyCollection<RecruitmentWorld> worlds,
            int targetWorldId)
        {
            return RecruitmentAdvisorPolicy.Evaluate(
                candidates,
                worlds,
                targetWorldId);
        }

        private static RecruitmentCandidate Candidate(
            string id,
            params string[] skills)
        {
            return new RecruitmentCandidate(id, skills);
        }

        private static RecruitmentWorld World(
            int id,
            string name,
            params (string Skill, int Count)[] coverage)
        {
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var item in coverage)
            {
                counts[item.Skill] = item.Count;
            }

            return new RecruitmentWorld(id, name, 5, counts);
        }
    }
}
