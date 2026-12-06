using System.Security.Claims;
using ClinicBook.Data;
using ClinicBook.Models;
using ClinicBook.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClinicBook.Controllers;

[Authorize]
public class HoSoCaNhanController : Controller
{
    private readonly ClinicBookContext _context;

    public HoSoCaNhanController(ClinicBookContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var idText = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(idText, out int id))
            return Challenge();

        var taiKhoan = await _context.TaiKhoans
            .Include(x => x.BenhNhan)
            .Include(x => x.BacSi)
            .FirstOrDefaultAsync(x => x.MaTaiKhoan == id);

        if (taiKhoan == null)
            return NotFound();

        var model = new HoSoCaNhanViewModel
        {
            HoTen = taiKhoan.HoTen,
            Email = taiKhoan.Email,
            SoDienThoai = taiKhoan.SoDienThoai,
            NgaySinh = taiKhoan.BenhNhan?.NgaySinh ?? taiKhoan.BacSi?.NgaySinh,
            GioiTinh = taiKhoan.BenhNhan?.GioiTinh,
            DiaChi = taiKhoan.BenhNhan?.DiaChi
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(HoSoCaNhanViewModel model)
    {
        var idText = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(idText, out int id))
            return Challenge();

        var taiKhoan = await _context.TaiKhoans
            .Include(x => x.BenhNhan)
            .Include(x => x.BacSi)
            .FirstOrDefaultAsync(x => x.MaTaiKhoan == id);

        if (taiKhoan == null)
            return NotFound();

        var email = model.Email.Trim();

        if (await _context.TaiKhoans.AnyAsync(x =>
            x.MaTaiKhoan != id && x.Email == email))
        {
            ModelState.AddModelError(nameof(model.Email), "Email đã được tài khoản khác sử dụng.");
        }

        if (!ModelState.IsValid)
            return View(model);

        taiKhoan.HoTen = model.HoTen.Trim();
        taiKhoan.Email = email;
        taiKhoan.SoDienThoai = string.IsNullOrWhiteSpace(model.SoDienThoai)
            ? null : model.SoDienThoai.Trim();

        if (User.IsInRole("BenhNhan") && taiKhoan.BenhNhan != null)
        {
            taiKhoan.BenhNhan.NgaySinh = model.NgaySinh;
            taiKhoan.BenhNhan.GioiTinh = model.GioiTinh;
            taiKhoan.BenhNhan.DiaChi = model.DiaChi?.Trim();
        }

        if (User.IsInRole("BacSi") && taiKhoan.BacSi != null)
        {
            taiKhoan.BacSi.NgaySinh = model.NgaySinh;
        }

        await _context.SaveChangesAsync();

        // Cap nhat ten hien thi tren Cookie dang dang nhap
        var claims = User.Claims
            .Where(c => c.Type != ClaimTypes.Name)
            .ToList();

        claims.Add(new Claim(ClaimTypes.Name, taiKhoan.HoTen));

        var identity = new ClaimsIdentity(
            claims,
            CookieAuthenticationDefaults.AuthenticationScheme);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity));

        TempData["Success"] = "Cập nhật hồ sơ cá nhân thành công.";
        return RedirectToAction(nameof(Index));
    }
}
