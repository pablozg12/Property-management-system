using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace PropertyManagement.Pages;

public class IndexModel : PageModel
{
    public IActionResult OnGet()
    {
        // Los administradores empiezan en la lista de clientes
        if (User.IsInRole(PropertyManagement.Models.Roles.Admin))
        {
            return RedirectToAction("ListUsers", "Users");
        }

        return RedirectToAction("Index","Catalog");
    }
}
