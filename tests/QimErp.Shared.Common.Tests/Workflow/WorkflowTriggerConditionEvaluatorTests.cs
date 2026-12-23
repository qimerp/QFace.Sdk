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

    private sealed class SpendRequest : TestWorkflowEntity
    {
        public SpendKind Kind { get; set; }
        public Money? Total { get; set; }
        public string? Department { get; set; }
        public DateTime NeededAt { get; set; } = new(2026, 12, 23, 15, 30, 0, DateTimeKind.Utc);
        public bool IsUrgent { get; set; }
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
    [InlineData("Total", In, "10, 50000.00", true)]
    [InlineData("Kind", NotIn, "capital", true)]
    [InlineData("IsUrgent", WorkflowOperators.Equals, "true", true)]
    [InlineData("NeededAt", WorkflowOperators.Equals, "2026-12-23", true)]
    [InlineData("NeededAt", GreaterThan, "2026-12-23", false)]
    [InlineData("NeededAt", GreaterThan, "2026-12-23T15:00:00Z", true)]
    [InlineData("Department", WorkflowOperators.Equals, "", true)]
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
    [InlineData("Total", GreaterThan, "100,000")]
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
