using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PropertyManagement.Models;
using PropertyManagement.Services;
using PropertyManagement.ViewModels;

namespace PropertyManagement.Controllers
{
    [Authorize(Roles = Roles.Admin)]
    public class AdminsController : Controller
    {
        private readonly UserService _userService;

        public AdminsController(UserService userService)
        {
            _userService = userService;
        }

        // GET: /Admins
        public async Task<IActionResult> Index()
        {
            var users = await _userService.GetAllUsersAsync();
            // Filtramos solo los administradores para mostrarlos en su propia vista
            var admins = users.OfType<UserAdmin>().ToList(); 
            return View(admins);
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
        public async Task<IActionResult> Create(RegisterUserViewModel model)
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
                Password = model.Password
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
    }
}