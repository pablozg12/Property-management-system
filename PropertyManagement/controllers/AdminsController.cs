using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PropertyManagement.Models;
using PropertyManagement.Services;
using PropertyManagement.ViewModels;

namespace PropertyManagement.Controllers
{
    [Authorize(Roles = Roles.SuperAdmin)]
    public class AdminsController : Controller
    {
        private readonly UserService _userService;

        public AdminsController(UserService userService)
        {
            _userService = userService;
        }

        private long CurrentUserId => long.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        // GET: /Admins
        public async Task<IActionResult> Index()
        {
            return View(await GetListAsync());
        }

        // GET: /Admins/Create
        [HttpGet]
        public IActionResult Create()
        {
            return View(); // Muestra el formulario de registro de admin
        }

        // POST: /Admins/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(RegisterAdminViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var admin = new UserAdmin
            {
                Name = model.Name,
                LastNamePaternal = model.LastNamePaternal,
                LastNameMaternal = model.LastNameMaternal,
                PhoneNum = model.PhoneNum,
                Email = model.Email,
                Password = model.Password,
                IsSuperAdmin = model.IsSuperAdmin
            };

            try
            {
                await _userService.RegisterAdminAsync(admin);
                return RedirectToAction(nameof(Index));
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError("", ex.Message);
                return View(model);
            }
        }

        // POST: /Admins/Edit
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit([Bind(Prefix = "Form")] EditAdminViewModel form)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    var saved = await _userService.UpdateAdminAsync(new UserAdmin
                    {
                        IdUser = form.Id,
                        Name = form.Name,
                        LastNamePaternal = form.LastNamePaternal,
                        LastNameMaternal = form.LastNameMaternal,
                        PhoneNum = form.PhoneNum,
                        Email = form.Email,
                        IsSuperAdmin = form.IsSuperAdmin
                    }, form.NewPassword, CurrentUserId);

                    return saved ? RedirectToAction(nameof(Index)) : NotFound();
                }
                catch (InvalidOperationException ex)
                {
                    ModelState.AddModelError("", ex.Message);
                }
            }

            var list = await GetListAsync();
            list.Form = form;
            list.ShowForm = true;
            return View(nameof(Index), list);
        }

        // POST: /Admins/ChangeAccess/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangeAccess(long id, bool active)
        {
            try
            {
                if (!await _userService.SetAdminActiveAsync(id, active, CurrentUserId))
                {
                    TempData["Error"] = "El administrador ya no existe.";
                }
            }
            catch (InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;
            }

            return RedirectToAction(nameof(Index));
        }

        private async Task<AdminListViewModel> GetListAsync()
        {
            var admins = await _userService.GetAdminsAsync();
            return new AdminListViewModel { Admins = admins, CurrentUserId = CurrentUserId };
        }
    }
}
