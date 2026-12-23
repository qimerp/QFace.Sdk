using System.Text.Json;
using FluentAssertions;
using QimErp.Shared.Common.Entities.ValueObjects;
using QimErp.Shared.Common.Services.Workflow;
using QimErp.Shared.Common.Workflow.Entities;
using QimErp.Shared.Common.Workflow.Enums;
using Xunit;
using static QimErp.Shared.Common.Workflow.Enums.WorkflowOperators;

namespace QimErp.Shared.Common.Tests.Workflow;

public class WorkflowTriggerConditionEvaluatorTests
{
    private enum SpendKind { Operating, Capital }

    [Flags]
    private enum Tags { None = 0, Rush = 1, Fragile = 2 }

    private static readonly Guid Category = Guid.Parse("5f0c2b1e-6a0d-4c57-9b8e-2f4f6f3a1d77");

    private sealed class SpendRequest : TestWorkflowEntity
    {
        public SpendKind Kind { get; set; }
        public Money? Total { get; set; }
        public string? Department { get; set; }
        public DateTime NeededAt { get; set; } = new(2026, 12, 23, 15, 30, 0, DateTimeKind.Utc);
        public bool IsUrgent { get; set; }
        public Guid CategoryId { get; set; } = Category;
        public Tags Tags { get; set; } = Tags.Rush | Tags.Fragile;
    }

    private static WorkflowTriggerCondition Rule(
        string field, WorkflowOperators @operator, string value, WorkflowLogicOperator? logic = null) =>
        new() { Field = field, Operator = @operator, Value = value, Logic = logic };

    private static SpendRequest Spend(SpendKind kind = SpendKind.Operating, decimal total = 0, string? department = null) =>
        new() { Kind = kind, Total = Money.Of(total, "GHS"), Department = department };

    [Theory]
    [InlineData("Capital", 10, "Works", true)]
    [InlineData("Operating", 150000, "Works", true)]
    [InlineData("Capital", 150000, "Sales", false)]
    [InlineData("Operating", 10, "Works", false)]
    public void MixedAndOr_IsReadTopToBottom(string kind, decimal total, string department, bool expected)
    {
        WorkflowTriggerCondition[] rules =
        [
            Rule("Kind", WorkflowOperators.Equals, "Capital"),
            Rule("Total", GreaterThan, "100000", WorkflowLogicOperator.Or),
            Rule("Department", WorkflowOperators.Equals, "Works", WorkflowLogicOperator.And)
        ];

        WorkflowTriggerConditionEvaluator.EvaluateAll(Spend(Enum.Parse<SpendKind>(kind), total, department), rules)
            .Should().Be(expected);
    }

    [Fact]
    public void RuleStoredBeforeOrExisted_StillMeansAnd()
    {
        var rules = JsonSerializer.Deserialize<List<WorkflowTriggerCondition>>(
            """[{"Field":"Kind","Operator":0,"Value":"Capital"},{"Field":"Department","Operator":0,"Value":"Works"}]""")!;

        WorkflowTriggerConditionEvaluator.EvaluateAll(Spend(SpendKind.Capital, department: "Sales"), rules).Should().BeFalse();
        WorkflowTriggerConditionEvaluator.EvaluateAll(Spend(SpendKind.Capital, department: "Works"), rules).Should().BeTrue();
    }

    [Theory]
    [InlineData("total", WorkflowOperators.Equals, "50000", true)]
    [InlineData("Total", GreaterThan, "50000", false)]
    [InlineData("Total", GreaterThan, "10,000", true)]
    [InlineData("Total", In, "10, 50000.00", true)]
    [InlineData("Kind", StartsWith, "oper", true)]
    [InlineData("CategoryId", WorkflowOperators.Equals, "5F0C2B1E6A0D4C579B8E2F4F6F3A1D77", true)]
    [InlineData("Kind", NotIn, "capital", true)]
    [InlineData("IsUrgent", WorkflowOperators.Equals, "true", true)]
    [InlineData("NeededAt", WorkflowOperators.Equals, "2026-12-23", true)]
    [InlineData("NeededAt", GreaterThan, "2026-12-23", false)]
    [InlineData("NeededAt", GreaterThan, "2026-12-23T15:00:00Z", true)]
    [InlineData("Department", WorkflowOperators.Equals, "", true)]
    [InlineData("CategoryId", WorkflowOperators.Equals, "", false)]
    [InlineData("NeededAt", NotEquals, "", true)]
    [InlineData("Department", NotEquals, "Works", true)]
    public void ComparesByValue(string field, WorkflowOperators @operator, string value, bool expected)
    {
        var document = Spend(total: 50000.00m);
        document.IsUrgent = true;

        WorkflowTriggerConditionEvaluator.EvaluateAll(document, [Rule(field, @operator, value)]).Should().Be(expected);
    }

    [Theory]
    [InlineData("", WorkflowOperators.Equals, "x")]
    [InlineData("Missing", WorkflowOperators.Equals, "x")]
    [InlineData("Details", WorkflowOperators.Equals, "x")]
    [InlineData("Total", GreaterThanOrEqual, "a lot")]
    [InlineData("Total", GreaterThan, "10,5")]
    [InlineData("Total", GreaterThan, "0,500")]
    [InlineData("Total", In, "5, 10,500")]
    [InlineData("CategoryId", WorkflowOperators.Equals, "00000000-0000-0000-0000-000000000000")]
    [InlineData("NeededAt", WorkflowOperators.Equals, "0001-01-01")]
    [InlineData("CategoryId", WorkflowOperators.Equals, "Travel")]
    [InlineData("CategoryId", StartsWith, "5f0c")]
    [InlineData("Tags", WorkflowOperators.Equals, "Rush")]
    [InlineData("Kind", Contains, "Captial")]
    [InlineData("Total", Contains, "5")]
    [InlineData("Kind", GreaterThan, "Capital")]
    [InlineData("Kind", WorkflowOperators.Equals, "Captial")]
    [InlineData("NeededAt", WorkflowOperators.LessThan, "23/12/2026")]
    [InlineData("Department", In, " , ")]
    public void RuleThatCannotBeChecked_IsRefusedEvenWhenAnotherRuleWouldDecide(string field, WorkflowOperators @operator, string value)
    {
        var act = () => WorkflowTriggerConditionEvaluator.EvaluateAll(
            Spend(SpendKind.Capital, 5),
            [Rule("Kind", WorkflowOperators.Equals, "Capital"), Rule(field, @operator, value, WorkflowLogicOperator.Or)]);

        act.Should().Throw<WorkflowTriggerConditionException>().Which.IsDocumentIncomplete.Should().BeFalse();
    }

    [Theory]
    [InlineData("USD", 50000, 12, true)]
    [InlineData("NGN", 150000, 0.01, false)]
    public void MoneyIsComparedInTheCompanyCurrency(string currency, decimal amount, decimal rate, bool expected)
    {
        var document = Spend();
        document.Total = Money.Of(amount, currency).WithExchangeRate(rate);

        WorkflowTriggerConditionEvaluator.EvaluateAll(document, [Rule("Total", GreaterThan, "100000")]).Should().Be(expected);
    }

    [Fact]
    public void ValueTheDocumentShouldNeverHold_IsRefusedNotReadAsNotMet()
    {
        var unknownKind = Spend((SpendKind)99);
        var unsetDate = Spend();
        unsetDate.NeededAt = default;
        var zeroRate = Spend(total: 500000);
        zeroRate.Total!.ExchangeRate = 0;

        var kind = () => WorkflowTriggerConditionEvaluator.EvaluateAll(unknownKind, [Rule("Kind", WorkflowOperators.Equals, "Capital")]);
        var date = () => WorkflowTriggerConditionEvaluator.EvaluateAll(unsetDate, [Rule("NeededAt", GreaterThan, "2026-01-01")]);

        WorkflowTriggerConditionEvaluator.EvaluateAll(unsetDate, [Rule("NeededAt", WorkflowOperators.Equals, "")]).Should().BeTrue();
        kind.Should().Throw<WorkflowTriggerConditionException>().Which.IsDocumentIncomplete.Should().BeTrue();
        date.Should().Throw<WorkflowTriggerConditionException>().Which.IsDocumentIncomplete.Should().BeTrue();
        var rate = () => WorkflowTriggerConditionEvaluator.EvaluateAll(zeroRate, [Rule("Total", GreaterThan, "100000")]);
        rate.Should().Throw<WorkflowTriggerConditionException>().Which.IsDocumentIncomplete.Should().BeTrue();
    }

    [Fact]
    public void EmptyAmount_IsRefusedOnlyWhenTheAnswerDependsOnIt()
    {
        var document = Spend(SpendKind.Capital);
        document.Total = null;
        var amount = Rule("Total", GreaterThan, "100", WorkflowLogicOperator.Or);

        WorkflowTriggerConditionEvaluator.EvaluateAll(document, [Rule("Kind", WorkflowOperators.Equals, "Capital"), amount])
            .Should().BeTrue();

        var act = () => WorkflowTriggerConditionEvaluator.EvaluateAll(document, [Rule("Kind", WorkflowOperators.Equals, "Operating"), amount]);
        act.Should().Throw<WorkflowTriggerConditionException>()
            .Where(e => e.IsDocumentIncomplete && e.Message.Contains("Total"));
    }

    [Fact]
    public void MatchedUpdateRouteWithoutAWorkflow_IsRefused()
    {
        var config = new EntityWorkflowConfig
        {
            EnableWorkflowForUpdate = true,
            UpdateWorkflowRoutes = [new WorkflowOperationRoute { Priority = 1, WorkflowCode = " " }]
        };

        var act = () => WorkflowRouteResolver.ResolveUpdateRoute(config, new HashSet<string> { "Title" }, Spend());

        act.Should().Throw<WorkflowTriggerConditionException>();
    }
}
