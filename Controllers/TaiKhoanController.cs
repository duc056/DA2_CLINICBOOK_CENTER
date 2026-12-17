using System.Security.Claims;
using ClinicBook.Data;
using ClinicBook.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace ClinicBook.Controllers
{
    [Authorize(Roles = "QuanTriVien")]
    public class TaiKhoanController : Controller
    {
        private readonly ClinicBookContext _context;
        private readonly IPasswordHasher<TaiKhoan> _passwordHasher;

        public TaiKhoanController(
            ClinicBookContext context,
            IPasswordHasher<TaiKhoan> passwordHasher)
        {
            _context = context;
            _passwordHasher = passwordHasher;
        }

        public async Task<IActionResult> Index(string? search, int page = 1)
        {
            const int pageSize = 10;

            var query = _context.TaiKhoans
                .Include(t => t.MaVaiTroNavigation)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();

                query = query.Where(t =>
                    t.HoTen.Contains(search) ||
                    t.Email.Contains(search) ||
                    t.TenDangNhap.Contains(search) ||
                    (t.SoDienThoai != null && t.SoDienThoai.Contains(search)));
            }

            int totalItems = await query.CountAsync();
            int totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);

            if (page < 1) page = 1;
            if (totalPages > 0 && page > totalPages) page = totalPages;

            var danhSach = await query
                .OrderBy(t => t.MaTaiKhoan)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.Search = search;
            ViewBag.Page = page;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalItems = totalItems;

            return View(danhSach);
        }

        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var taiKhoan = await _context.TaiKhoans
                .Include(t => t.MaVaiTroNavigation)
                .FirstOrDefaultAsync(t => t.MaTaiKhoan == id);

            if (taiKhoan == null) return NotFound();

            return View(taiKhoan);
        }

        public IActionResult Create()
        {
            LoadRoles();
            return View(new TaiKhoan { TrangThai = true });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("MaVaiTro,TenDangNhap,Email,MatKhauHash,HoTen,SoDienThoai,AnhDaiDien,TrangThai")]
            TaiKhoan taiKhoan)
        {
            // Biểu mẫu chỉ gửi mã vai trò, không gửi đối tượng điều hướng.
            ModelState.Remove(nameof(TaiKhoan.MaVaiTroNavigation));

            if (string.IsNullOrWhiteSpace(taiKhoan.MatKhauHash))
                ModelState.AddModelError("MatKhauHash", "Vui lòng nhập mật khẩu.");

            if (await _context.TaiKhoans.AnyAsync(t =>
                t.TenDangNhap == taiKhoan.TenDangNhap))
                ModelState.AddModelError("TenDangNhap", "Tên đăng nhập đã tồn tại.");

            if (await _context.TaiKhoans.AnyAsync(t =>
                t.Email == taiKhoan.Email))
                ModelState.AddModelError("Email", "Email đã được sử dụng.");

            if (ModelState.IsValid)
            {
                string matKhau = taiKhoan.MatKhauHash;

                taiKhoan.MatKhauHash =
                    _passwordHasher.HashPassword(taiKhoan, matKhau);

                taiKhoan.NgayTao = DateTime.Now;

                _context.TaiKhoans.Add(taiKhoan);
                await _context.SaveChangesAsync();

                TempData["ThongBao"] = "Tạo tài khoản thành công.";
                return RedirectToAction(nameof(Index));
            }

            LoadRoles(taiKhoan.MaVaiTro);
            return View(taiKhoan);
        }

        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var taiKhoan = await _context.TaiKhoans.FindAsync(id);

            if (taiKhoan == null) return NotFound();

            LoadRoles(taiKhoan.MaVaiTro);
            return View(taiKhoan);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, TaiKhoan input)
        {
            var taiKhoan = await _context.TaiKhoans.FindAsync(id);
            if (taiKhoan == null) return NotFound();

            string? currentId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (currentId == id.ToString() && taiKhoan.MaVaiTro != input.MaVaiTro)
                ModelState.AddModelError("MaVaiTro", "Không thể tự thay đổi vai trò.");

            if (currentId == id.ToString() && !input.TrangThai)
                ModelState.AddModelError("TrangThai", "Không thể tự khóa tài khoản.");

            if (await _context.TaiKhoans.AnyAsync(t =>
                t.MaTaiKhoan != id && t.TenDangNhap == input.TenDangNhap))
                ModelState.AddModelError("TenDangNhap", "Tên đăng nhập đã tồn tại.");

            if (await _context.TaiKhoans.AnyAsync(t =>
                t.MaTaiKhoan != id && t.Email == input.Email))
                ModelState.AddModelError("Email", "Email đã được sử dụng.");

            // Các trường không được sửa trong biểu mẫu.
            ModelState.Remove(nameof(TaiKhoan.MatKhauHash));
            ModelState.Remove(nameof(TaiKhoan.MaVaiTroNavigation));
            ModelState.Remove(nameof(TaiKhoan.NgayTao));

            if (ModelState.IsValid)
            {
                taiKhoan.MaVaiTro = input.MaVaiTro;
                taiKhoan.TenDangNhap = input.TenDangNhap;
                taiKhoan.Email = input.Email;
                taiKhoan.HoTen = input.HoTen;
                taiKhoan.SoDienThoai = input.SoDienThoai;
                taiKhoan.AnhDaiDien = input.AnhDaiDien;
                taiKhoan.TrangThai = input.TrangThai;

                await _context.SaveChangesAsync();
                TempData["ThongBao"] = "Cập nhật tài khoản thành công.";
                return RedirectToAction(nameof(Index));
            }

            LoadRoles(input.MaVaiTro);
            return View(input);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DoiTrangThai(int id)
        {
            var taiKhoan = await _context.TaiKhoans.FindAsync(id);

            if (taiKhoan == null) return NotFound();

            // Không yêu cầu mật khẩu khi sửa thông tin tài khoản.
            ModelState.Remove(nameof(TaiKhoan.MatKhauHash));
            ModelState.Remove(nameof(TaiKhoan.MaVaiTroNavigation));

            string? currentId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (currentId == id.ToString())
            {
                TempData["Error"] = "Không thể tự khóa tài khoản đang đăng nhập.";
                return RedirectToAction(nameof(Index));
            }

            taiKhoan.TrangThai = !taiKhoan.TrangThai;
            await _context.SaveChangesAsync();

            TempData["ThongBao"] = taiKhoan.TrangThai
                ? "Đã mở khóa tài khoản."
                : "Đã khóa tài khoản.";

            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();

            var taiKhoan = await _context.TaiKhoans
                .Include(t => t.MaVaiTroNavigation)
                .FirstOrDefaultAsync(t => t.MaTaiKhoan == id);

            if (taiKhoan == null) return NotFound();

            if (User.FindFirstValue(ClaimTypes.NameIdentifier) == id.Value.ToString())
            {
                TempData["Error"] = "Không thể xóa tài khoản đang đăng nhập.";
                return RedirectToAction(nameof(Index));
            }

            return View(taiKhoan);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            if (User.FindFirstValue(ClaimTypes.NameIdentifier) == id.ToString())
            {
                TempData["Error"] = "Không thể xóa tài khoản đang đăng nhập.";
                return RedirectToAction(nameof(Index));
            }

            var taiKhoan = await _context.TaiKhoans.FindAsync(id);

            if (taiKhoan == null) return NotFound();

            _context.TaiKhoans.Remove(taiKhoan);

            try
            {
                await _context.SaveChangesAsync();
                TempData["ThongBao"] = "Đã xóa tài khoản.";
            }
            catch (DbUpdateException)
            {
                TempData["Error"] =
                    "Không thể xóa tài khoản vì đang được sử dụng ở dữ liệu khác.";
            }

            return RedirectToAction(nameof(Index));
        }

        private void LoadRoles(int? selectedId = null)
        {
            ViewData["MaVaiTro"] = new SelectList(
                _context.VaiTros,
                "MaVaiTro",
                "TenVaiTro",
                selectedId);
        }
    }
}




