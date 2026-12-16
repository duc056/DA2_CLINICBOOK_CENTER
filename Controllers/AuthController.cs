using System.Security.Claims;
using ClinicBook.Data;
using ClinicBook.Models;
using ClinicBook.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClinicBook.Controllers;

public class AuthController : Controller
{
    private static string? _hashGia;

    private const string ThongBaoDangKyKhongHopLe =
        "Không thể tạo tài khoản với thông tin này. Vui lòng kiểm tra lại hoặc dùng thông tin khác.";

    private readonly ClinicBookContext _context;
    private readonly IPasswordHasher<TaiKhoan> _passwordHasher;

    public AuthController(
        ClinicBookContext context,
        IPasswordHasher<TaiKhoan> passwordHasher)
    {
        _context = context;
        _passwordHasher = passwordHasher;
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Dashboard");

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var taiKhoan = await _context.TaiKhoans
            .Include(t => t.MaVaiTroNavigation)
            .FirstOrDefaultAsync(t => t.TenDangNhap == model.TenDangNhap);

        // Một thông báo chung cho mọi trường hợp để không lộ tài khoản có tồn tại hay không.
        // Luôn băm một lần để thời gian phản hồi cũng không tiết lộ điều đó.
        var nguoiDung = taiKhoan ?? new TaiKhoan();
        var hashXacThuc = taiKhoan?.MatKhauHash
            ?? (_hashGia ??= _passwordHasher.HashPassword(
                   new TaiKhoan(), Guid.NewGuid().ToString("N")));

        var result = _passwordHasher.VerifyHashedPassword(
            nguoiDung,
            hashXacThuc,
            model.MatKhau
        );

        if (taiKhoan == null ||
            !taiKhoan.TrangThai ||
            result == PasswordVerificationResult.Failed)
        {
            ModelState.AddModelError("", "Tên đăng nhập hoặc mật khẩu không đúng.");
            return View(model);
        }

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            taiKhoan.MatKhauHash =
                _passwordHasher.HashPassword(taiKhoan, model.MatKhau);

            await _context.SaveChangesAsync();
        }

        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, taiKhoan.MaTaiKhoan.ToString()),
            new Claim(ClaimTypes.Name, taiKhoan.HoTen),
            new Claim(ClaimTypes.Role, taiKhoan.MaVaiTroNavigation.TenVaiTro),
            new Claim("TenDangNhap", taiKhoan.TenDangNhap),
            new Claim("MaVaiTro", taiKhoan.MaVaiTro.ToString())
        };

        var identity = new ClaimsIdentity(
            claims,
            CookieAuthenticationDefaults.AuthenticationScheme
        );

        var principal = new ClaimsPrincipal(identity);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = model.GhiNhoDangNhap,
                ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8)
            }
        );

        if (!string.IsNullOrEmpty(model.ReturnUrl) &&
            Url.IsLocalUrl(model.ReturnUrl))
        {
            return Redirect(model.ReturnUrl);
        }

        return RedirectToAction("Index", "Dashboard");
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(
            CookieAuthenticationDefaults.AuthenticationScheme
        );

        return RedirectToAction("Login", "Auth");
    }

    [AllowAnonymous]
    public IActionResult AccessDenied()
    {
        return View();
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Dashboard");

        return View(new RegisterViewModel());
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var tenDangNhap = model.TenDangNhap.Trim();
        var email = model.Email.Trim();

        // Thông báo chung, không cho biết tên đăng nhập hay email nào đã tồn tại.
        if (await _context.TaiKhoans.AnyAsync(x => x.TenDangNhap == tenDangNhap || x.Email == email))
            ModelState.AddModelError(string.Empty, ThongBaoDangKyKhongHopLe);

        if (!ModelState.IsValid)
            return View(model);

        var vaiTroBenhNhan = await _context.VaiTros
            .SingleOrDefaultAsync(x => x.TenVaiTro == "BenhNhan");

        if (vaiTroBenhNhan == null)
        {
            ModelState.AddModelError(string.Empty, "Chưa thể đăng ký tài khoản lúc này. Vui lòng liên hệ quản trị viên.");
            return View(model);
        }

        var taiKhoan = new TaiKhoan
        {
            MaVaiTro = vaiTroBenhNhan.MaVaiTro,
            TenDangNhap = tenDangNhap,
            Email = email,
            MatKhauHash = string.Empty,
            HoTen = model.HoTen.Trim(),
            SoDienThoai = string.IsNullOrWhiteSpace(model.SoDienThoai)
                ? null : model.SoDienThoai.Trim(),
            TrangThai = true,
            NgayTao = DateTime.Now
        };

        taiKhoan.MatKhauHash = _passwordHasher.HashPassword(taiKhoan, model.MatKhau);

        var benhNhan = new BenhNhan
        {
            MaTaiKhoanNavigation = taiKhoan,
            NgaySinh = model.NgaySinh,
            GioiTinh = model.GioiTinh,
            DiaChi = model.DiaChi,
            NgayTao = DateTime.Now
        };

        _context.TaiKhoans.Add(taiKhoan);
        _context.BenhNhans.Add(benhNhan);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            ModelState.AddModelError(string.Empty,
                ThongBaoDangKyKhongHopLe);
            return View(model);
        }

        TempData["RegisterSuccess"] = "Đăng ký tài khoản thành công. Vui lòng đăng nhập.";
        return RedirectToAction(nameof(Login));
    }
}


