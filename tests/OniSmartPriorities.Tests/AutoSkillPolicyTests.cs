using Xunit;

namespace OniSmartPriorities.Tests
{
    public sealed class AutoSkillPolicyTests
    {
        [Fact]
        public void LearnsDirectInterestWhenMoraleRemainsSafe()
        {
            var plan = Choose(
                new[]
                {
                    Skill("Farming1", aptitude: true, expectation: 1, moraleBonus: 1)
                },
                points: 1,
                morale: 5,
                expectation: 5);

            Assert.NotNull(plan);
            Assert.Equal(new[] { "Farming1" }, plan!.SkillIds);
        }

        [Fact]
        public void PrefersDiggingOverEquallyShortRoute()
        {
            var plan = Choose(
                new[]
                {
                    Skill("Cooking1", aptitude: true, workSkillLevel: 9),
                    Skill("Mining1", aptitude: true, workSkillLevel: 1)
                },
                points: 1,
                morale: 20,
                expectation: 5);

            Assert.Equal(new[] { "Mining1" }, plan!.SkillIds);
        }

        [Fact]
        public void PrefersResearchEvenWithOneExtraPoint()
        {
            var plan = Choose(
                new[]
                {
                    Skill("Cooking1", aptitude: true),
                    Skill("Researching1"),
                    Skill("Researching2", new[] { "Researching1" }, aptitude: true)
                },
                points: 2,
                morale: 20,
                expectation: 5);

            Assert.Equal(new[] { "Researching1", "Researching2" }, plan!.SkillIds);
        }

        [Fact]
        public void DoesNotPreferDiggingWhenRouteIsMuchLonger()
        {
            var plan = Choose(
                new[]
                {
                    Skill("Cooking1", aptitude: true),
                    Skill("Mining1"),
                    Skill("Mining2", new[] { "Mining1" }),
                    Skill("Mining3", new[] { "Mining2" }, aptitude: true)
                },
                points: 3,
                morale: 20,
                expectation: 5);

            Assert.Equal(new[] { "Cooking1" }, plan!.SkillIds);
        }

        [Fact]
        public void IncludesNonInterestPrerequisitesInOrder()
        {
            var plan = Choose(
                new[]
                {
                    Skill("Research1", expectation: 1),
                    Skill(
                        "AtomicResearch",
                        new[] { "Research1" },
                        aptitude: true,
                        expectation: 2,
                        moraleBonus: 1)
                },
                points: 2,
                morale: 8,
                expectation: 5);

            Assert.NotNull(plan);
            Assert.Equal(
                new[] { "Research1", "AtomicResearch" },
                plan!.SkillIds);
        }

        [Fact]
        public void WaitsUntilTheWholeRouteIsAffordable()
        {
            var plan = Choose(
                new[]
                {
                    Skill("Research1", expectation: 1),
                    Skill(
                        "AtomicResearch",
                        new[] { "Research1" },
                        aptitude: true,
                        expectation: 2,
                        moraleBonus: 1)
                },
                points: 1,
                morale: 8,
                expectation: 5);

            Assert.Null(plan);
        }

        [Fact]
        public void DoesNotCreateMoraleDebt()
        {
            var plan = Choose(
                new[]
                {
                    Skill("Research1", expectation: 1),
                    Skill(
                        "AtomicResearch",
                        new[] { "Research1" },
                        aptitude: true,
                        expectation: 2,
                        moraleBonus: 1)
                },
                points: 2,
                morale: 5,
                expectation: 5);

            Assert.Null(plan);
        }

        [Fact]
        public void AlreadyMasteredPrerequisitesCostNoPointOrMorale()
        {
            var plan = Choose(
                new[]
                {
                    Skill("Research1", expectation: 1),
                    Skill(
                        "AtomicResearch",
                        new[] { "Research1" },
                        aptitude: true,
                        expectation: 2,
                        moraleBonus: 1)
                },
                mastered: new HashSet<string> { "Research1" },
                points: 1,
                morale: 6,
                expectation: 5);

            Assert.NotNull(plan);
            Assert.Equal(new[] { "AtomicResearch" }, plan!.SkillIds);
        }

        [Fact]
        public void ChoosesTheShortestSafeRouteFirst()
        {
            var plan = Choose(
                new[]
                {
                    Skill(
                        "Cooking1",
                        aptitude: true,
                        expectation: 1,
                        moraleBonus: 1,
                        workSkillLevel: 2),
                    Skill("Hauling1", expectation: 1),
                    Skill(
                        "Hauling2",
                        new[] { "Hauling1" },
                        aptitude: true,
                        expectation: 2,
                        moraleBonus: 1,
                        workSkillLevel: 20)
                },
                points: 2,
                morale: 10,
                expectation: 5);

            Assert.NotNull(plan);
            Assert.Equal("Cooking1", plan!.TargetSkillId);
        }

        [Fact]
        public void UsesStrongestWorkSkillToBreakEqualLengthTies()
        {
            var plan = Choose(
                new[]
                {
                    Skill(
                        "Cooking1",
                        aptitude: true,
                        expectation: 1,
                        moraleBonus: 1,
                        workSkillLevel: 4),
                    Skill(
                        "Mining1",
                        aptitude: true,
                        expectation: 1,
                        moraleBonus: 1,
                        workSkillLevel: 12)
                },
                points: 1,
                morale: 5,
                expectation: 5);

            Assert.NotNull(plan);
            Assert.Equal("Mining1", plan!.TargetSkillId);
        }

        [Fact]
        public void IgnoresBrokenOrCyclicRoutes()
        {
            var plan = Choose(
                new[]
                {
                    Skill(
                        "BrokenHeart",
                        new[] { "Missing" },
                        aptitude: true,
                        moraleBonus: 1),
                    Skill(
                        "CycleA",
                        new[] { "CycleB" },
                        aptitude: true,
                        moraleBonus: 1),
                    Skill("CycleB", new[] { "CycleA" })
                },
                points: 3,
                morale: 10,
                expectation: 0);

            Assert.Null(plan);
        }

        [Fact]
        public void IgnoresRoutesUnavailableToTheDuplicantModel()
        {
            var plan = Choose(
                new[]
                {
                    Skill("OrganicOnly", canLearn: false),
                    Skill(
                        "BionicHeart",
                        new[] { "OrganicOnly" },
                        aptitude: true,
                        moraleBonus: 1)
                },
                points: 2,
                morale: 10,
                expectation: 0);

            Assert.Null(plan);
        }

        private static AutoSkillPlan? Choose(
            IReadOnlyCollection<AutoSkillCandidate> skills,
            ISet<string>? mastered = null,
            int points = 1,
            float morale = 10,
            float expectation = 0)
        {
            return AutoSkillPolicy.ChoosePlan(
                skills,
                mastered ?? new HashSet<string>(),
                points,
                morale,
                expectation);
        }

        private static AutoSkillCandidate Skill(
            string id,
            IReadOnlyCollection<string>? prerequisites = null,
            bool aptitude = false,
            bool canLearn = true,
            int expectation = 1,
            int moraleBonus = 0,
            int workSkillLevel = 0)
        {
            // Un costrutor curtin rende leggibili i scenari dell'albero skill.
            return new AutoSkillCandidate(
                id,
                prerequisites ?? Array.Empty<string>(),
                aptitude,
                canLearn,
                expectation,
                moraleBonus,
                workSkillLevel);
        }
    }
}
