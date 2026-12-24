using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PropertyManagement.models;
using PropertyManagement.services;
using PropertyManagement.ViewModels;

namespace PropertyManagement.controllers
{
    [Authorize(Roles = Roles.Admin)]
    public class AdminsController : Controller
    {
        private readonly UserService _userService; // O tu AdminService si creaste uno específico

        public AdminsController(UserService userService)
        {
            _userService = userService;
        }

        // GET: /Admins/Index (Para listar administradores si lo deseas)
        public async Task<IActionResult> Index()
        {
            var users = await _userService.getAllUsersAsync();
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
                name = model.Name,
                lastNamePaternal = model.LastNamePaternal,
                lastNameMaternal = model.LastNameMaternal,
                phoneNum = model.PhoneNum,
                email = model.Email,
                password = model.Password
            };

            try
            {
                await _userService.registerAdminAsync(admin); 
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