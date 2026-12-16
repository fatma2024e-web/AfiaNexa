using MediLink.Models;
using MediLink.Security;
using MediLink.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MediLink.Pages.Help;

[Authorize]
public class IndexModel : PageModel
{
    private const string FallbackAnswer = "I don't have enough information to answer that.";

    private readonly UserContextService _userContext;
    private readonly HelpAssistantClient _helpClient;
    private readonly OperationalAiService _operationalAi;
    private readonly AuditService _audit;
    private readonly AppText _t;

    public IndexModel(
        UserContextService userContext,
        HelpAssistantClient helpClient,
        OperationalAiService operationalAi,
        AuditService audit,
        AppText t)
    {
        _userContext = userContext;
        _helpClient = helpClient;
        _operationalAi = operationalAi;
        _audit = audit;
        _t = t;
    }

    public CurrentStaffContext? Staff { get; set; }
    public CurrentPatientContext? PatientCtx { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        Staff = await _userContext.GetCurrentStaffAsync();
        PatientCtx = Staff is null ? await _userContext.GetCurrentPatientAsync() : null;

        if (Staff is null && PatientCtx is null)
        {
            return Challenge();
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAskAsync([FromBody] AskHelpRequest? request)
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        var patientCtx = staff is null ? await _userContext.GetCurrentPatientAsync() : null;
        if (staff is null && patientCtx is null)
        {
            return StatusCode(StatusCodes.Status401Unauthorized, new
            {
                error = "unauthorized",
                message = _t.Pick("يجب تسجيل الدخول لاستخدام المساعد الذكي.", "You must be signed in to use the AI Help Assistant.")
            });
        }

        var question = request?.Question?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(question))
        {
            return BadRequest(new
            {
                error = "invalid_question",
                message = _t.Pick("يرجى إدخال سؤال قبل الإرسال.", "Please enter a question before sending.")
            });
        }

        if (question.Length > 2000)
        {
            return BadRequest(new
            {
                error = "question_too_long",
                message = _t.Pick("يجب ألا يتجاوز السؤال 2000 حرف.", "Question must not exceed 2000 characters.")
            });
        }

        var history = (request?.History ?? [])
            .Where(h => (h.Role == "user" || h.Role == "assistant") && !string.IsNullOrWhiteSpace(h.Content))
            .TakeLast(4)
            .Select(h => new HelpChatTurn(h.Role!, h.Content!))
            .ToList();

        var ct = HttpContext.RequestAborted;
        var replyInArabic = question.Any(ch => ch is >= '\u0600' and <= '\u06FF');
        var plan = await _helpClient.PlanAsync(question, replyInArabic, ct);
        if (!plan.Succeeded)
        {
            await LogHelpEventAsync(staff, patientCtx, AuditOutcome.Failed, $"AI planner failed ({plan.ErrorCode ?? "unknown"}).");
            return StatusCode(503, new
            {
                error = plan.ErrorCode ?? "service_unavailable",
                message = plan.UserFriendlyError
            });
        }

        if (plan.Mode == "reject")
        {
            await LogHelpEventAsync(staff, patientCtx, AuditOutcome.Denied, "AI Help Assistant rejected out-of-scope, clinical, or prompt-injection request.");
            return new JsonResult(new
            {
                mode = "knowledge",
                answer = FallbackAnswer,
                grounded = false,
                sources = Array.Empty<string>(),
                records = Array.Empty<object>()
            });
        }

        if (plan.Mode == "clarify")
        {
            return new JsonResult(new
            {
                mode = "clarify",
                answer = plan.ClarifyMessage ?? _t.Pick("يرجى توضيح السؤال أو تحديد رقم التحويل.", "Please clarify your question or specify a referral ID."),
                grounded = true,
                sources = Array.Empty<string>(),
                records = Array.Empty<object>()
            });
        }

        if (plan.Mode == "operational" && !string.IsNullOrWhiteSpace(plan.Tool))
        {
            var toolResult = await _operationalAi.ExecuteToolAsync(
                plan.Tool,
                plan.Args,
                staff,
                patientCtx,
                replyInArabic,
                ct);

            if (!toolResult.Authorized)
            {
                return new JsonResult(new
                {
                    mode = "operational",
                    authorized = false,
                    tool = toolResult.ToolName,
                    answer = toolResult.SummaryText,
                    grounded = true,
                    retrievedAtUtc = toolResult.RetrievedAtUtc.ToString("yyyy-MM-dd HH:mm") + " UTC",
                    records = Array.Empty<object>()
                });
            }

            var formatted = await _helpClient.FormatOperationalAsync(question, toolResult, replyInArabic, ct);
            if (!formatted.Succeeded)
            {
                return StatusCode(503, new
                {
                    error = formatted.ErrorCode ?? "service_unavailable",
                    message = formatted.UserFriendlyError
                });
            }

            return new JsonResult(new
            {
                mode = "operational",
                authorized = true,
                tool = toolResult.ToolName,
                answer = formatted.Answer ?? toolResult.SummaryText,
                grounded = true,
                retrievedAtUtc = toolResult.RetrievedAtUtc.ToString("yyyy-MM-dd HH:mm") + " UTC",
                records = toolResult.Records.Select(r => new
                {
                    title = r.Title,
                    subtitle = r.Subtitle,
                    status = r.Status,
                    url = r.Url
                })
            });
        }

        var ragResult = await _helpClient.AskAsync(question, history, _t.IsArabic, ct);
        await LogHelpEventAsync(
            staff,
            patientCtx,
            ragResult.Succeeded ? AuditOutcome.Success : AuditOutcome.Failed,
            ragResult.Succeeded
                ? $"AI Knowledge Assistant query processed (grounded={ragResult.Grounded})."
                : $"AI Knowledge Assistant query failed ({ragResult.ErrorCode ?? "unknown"}).");

        if (!ragResult.Succeeded)
        {
            var statusCode = ragResult.ErrorCode is "invalid_question" ? 400 : 503;
            return StatusCode(statusCode, new
            {
                error = ragResult.ErrorCode ?? "service_unavailable",
                message = ragResult.UserFriendlyError
            });
        }

        return new JsonResult(new
        {
            mode = "knowledge",
            answer = ragResult.Answer,
            grounded = ragResult.Grounded,
            sources = ragResult.Sources,
            records = Array.Empty<object>()
        });
    }

    private async Task LogHelpEventAsync(
        CurrentStaffContext? staff,
        CurrentPatientContext? patientCtx,
        AuditOutcome outcome,
        string summary)
    {
        if (staff is not null)
        {
            await _audit.LogAsync(staff, AuditActions.AiAssistUsed, "HelpAssistant", "RAG", outcome, summary);
        }
        else if (patientCtx is not null)
        {
            await _audit.LogPatientEventAsync(patientCtx, AuditActions.AiAssistUsed, "HelpAssistant", "RAG", outcome, summary);
        }
    }

    public sealed class AskHelpRequest
    {
        public string? Question { get; set; }
        public List<AskHelpHistoryTurn>? History { get; set; }
    }

    public sealed class AskHelpHistoryTurn
    {
        public string? Role { get; set; }
        public string? Content { get; set; }
    }
}
