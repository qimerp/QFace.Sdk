namespace QimErp.Shared.Common.Services.Workflow;

public interface IDynamicHtmlGenerator
{
    string GenerateWorkflowProgressHtml(
        WorkflowDefinition workflowDefinition,
        string currentStepCode,
        DateTime initiatedAt,
        bool isRequester = false,
        bool isCompleted = false);

    string GenerateEmptyProgressHtml(DateTime initiatedAt);
}
