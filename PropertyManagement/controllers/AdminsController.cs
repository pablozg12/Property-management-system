using Microsoft.AspNetCore.Mvc;
using PropertyManagement.models;
using PropertyManagement.services;

namespace PropertyManagement.controllers
{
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
        public async Task<IActionResult> Create(UserAdmin admin)
        {
            try
            {
                // Asegúrate de tener un método en tu servicio para registrar admins, 
                // o usa tu lógica de negocio correspondiente
                await _userService.registerAdminAsync(admin); 
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", ex.Message);
                return View(admin);
            }
        }
    }
}