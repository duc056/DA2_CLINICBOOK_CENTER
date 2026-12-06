using System.Security.Claims;
using ClinicBook.Data;
using ClinicBook.Models;
using ClinicBook.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClinicBook.Controllers
{
    [Authorize]
    public class DoiMatKhauController : Controller
    {
        private readonly ClinicBookContext _context;
        private readonly IPasswordHasher<TaiKhoan> _passwordHasher;

        public DoiMatKhauController(
            ClinicBookContext context,
            IPasswordHasher<TaiKhoan> passwordHasher)
        {
            _context = context;
            _passwordHasher = passwordHasher;
        }

        [HttpGet]
        public IActionResult Index()
        {
            return View(new DoiMatKhauViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Index(DoiMatKhauViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var maTaiKhoan = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!int.TryParse(maTaiKhoan, out int id))
                return Forbid();

            var taiKhoan = await _context.TaiKhoans
                .FirstOrDefaultAsync(x => x.MaTaiKhoan == id);

            if (taiKhoan == null)
                return NotFound();

            var ketQua = _passwordHasher.VerifyHashedPassword(
                taiKhoan,
                taiKhoan.MatKhauHash,
                model.MatKhauHienTai
            );

            if (ketQua == PasswordVerificationResult.Failed)
            {
                ModelState.AddModelError(
                    nameof(model.MatKhauHienTai),
                    "Mật khẩu hiện tại không chính xác."
                );

                return View(model);
            }

            if (model.MatKhauMoi == model.MatKhauHienTai)
            {
                ModelState.AddModelError(
                    nameof(model.MatKhauMoi),
                    "Mật khẩu mới phải khác mật khẩu hiện tại."
                );

                return View(model);
            }

            taiKhoan.MatKhauHash = _passwordHasher.HashPassword(
                taiKhoan,
                model.MatKhauMoi
            );

            await _context.SaveChangesAsync();

            TempData["ThongBao"] = "Đổi mật khẩu thành công.";
            return RedirectToAction(nameof(Index));
        }
    }
}

