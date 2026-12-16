using MediLink.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MediLink.Pages;

[AllowAnonymous]
public class SetLanguageModel : PageModel
{
    public IActionResult OnGet(string lang = "ar", string? returnUrl = null)
    {
        var normalized = string.Equals(lang, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "ar";

        Response.Cookies.Append(
            AppText.CookieName,
            normalized,
            new CookieOptions
            {
                Expires = DateTimeOffset.UtcNow.AddYears(1),
                IsEssential = true,
                HttpOnly = false,
                SameSite = SameSiteMode.Lax
            });

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }

        return RedirectToPage("/Index");
    }
}
