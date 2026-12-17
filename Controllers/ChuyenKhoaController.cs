using ClinicBook.Data;
using ClinicBook.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClinicBook.Controllers
{
    [Authorize]
    public class ChuyenKhoaController : Controller
    {
        private readonly ClinicBookContext _context;

        public ChuyenKhoaController(ClinicBookContext context)
        {
            _context = context;
        }

        [Authorize(Roles = "QuanTriVien,NhanVienTiepNhan")]
        public async Task<IActionResult> Index(string? search, int page = 1)
        {
            const int pageSize = 10;

            var query = _context.ChuyenKhoas.AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();

                query = query.Where(c =>
                    (c.TenChuyenKhoa != null && c.TenChuyenKhoa.Contains(search)) ||
                    (c.MoTa != null && c.MoTa.Contains(search))
                );
            }

            var totalItems = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);

            page = totalPages > 0
                ? Math.Clamp(page, 1, totalPages)
                : 1;

            var danhSach = await query
                .OrderBy(c => c.MaChuyenKhoa)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.Search = search;
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalItems = totalItems;
            ViewBag.PageSize = pageSize;

            return View(danhSach);
        }

        [Authorize(Roles = "QuanTriVien,NhanVienTiepNhan")]
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
                return NotFound();

            var chuyenKhoa = await _context.ChuyenKhoas
                .FirstOrDefaultAsync(c => c.MaChuyenKhoa == id);

            if (chuyenKhoa == null)
                return NotFound();

            return View(chuyenKhoa);
        }

        [Authorize(Roles = "QuanTriVien")]
        public IActionResult Create()
        {
            return View(new ChuyenKhoa { TrangThai = true });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "QuanTriVien")]
        public async Task<IActionResult> Create(
            [Bind("TenChuyenKhoa,MoTa,TrangThai")] ChuyenKhoa chuyenKhoa)
        {
            await KiemTraTrungTen(chuyenKhoa);

            if (ModelState.IsValid)
            {
                try
                {
                    _context.ChuyenKhoas.Add(chuyenKhoa);
                    await _context.SaveChangesAsync();

                    TempData["Success"] = "Thêm chuyên khoa thành công.";
                    return RedirectToAction(nameof(Index));
                }
                catch (DbUpdateException)
                {
                    ModelState.AddModelError(
                        "",
                        "Không thể thêm chuyên khoa. Tên chuyên khoa có thể đã tồn tại.");
                }
            }

            return View(chuyenKhoa);
        }

        [Authorize(Roles = "QuanTriVien")]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
                return NotFound();

            var chuyenKhoa = await _context.ChuyenKhoas.FindAsync(id);

            if (chuyenKhoa == null)
                return NotFound();

            return View(chuyenKhoa);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "QuanTriVien")]
        public async Task<IActionResult> Edit(
            int id,
            [Bind("MaChuyenKhoa,TenChuyenKhoa,MoTa,TrangThai")] ChuyenKhoa model)
        {
            if (id != model.MaChuyenKhoa)
                return NotFound();

            await KiemTraTrungTen(model);

            if (!ModelState.IsValid)
                return View(model);

            var chuyenKhoa = await _context.ChuyenKhoas.FindAsync(id);

            if (chuyenKhoa == null)
                return NotFound();

            chuyenKhoa.TenChuyenKhoa = model.TenChuyenKhoa;
            chuyenKhoa.MoTa = model.MoTa;
            chuyenKhoa.TrangThai = model.TrangThai;

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        [Authorize(Roles = "QuanTriVien")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
                return NotFound();

            var chuyenKhoa = await _context.ChuyenKhoas
                .FirstOrDefaultAsync(c => c.MaChuyenKhoa == id);

            if (chuyenKhoa == null)
                return NotFound();

            return View(chuyenKhoa);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "QuanTriVien")]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var chuyenKhoa = await _context.ChuyenKhoas.FindAsync(id);

            if (chuyenKhoa == null)
                return NotFound();

            // Chuyên khoa đang phân công cho bác sĩ thì không được xóa.
            bool dangDuocDung = await _context.BacSiChuyenKhoas
                .AnyAsync(x => x.MaChuyenKhoa == id);

            if (dangDuocDung)
            {
                TempData["Error"] =
                    "Không thể xóa chuyên khoa vì đang được phân công cho bác sĩ. Bạn nên chuyển chuyên khoa sang ngừng hoạt động.";

                return RedirectToAction(nameof(Index));
            }

            try
            {
                _context.ChuyenKhoas.Remove(chuyenKhoa);
                await _context.SaveChangesAsync();

                TempData["Success"] = "Xóa chuyên khoa thành công.";
            }
            catch (DbUpdateException)
            {
                TempData["Error"] =
                    "Không thể xóa chuyên khoa vì vẫn còn dữ liệu liên quan trong hệ thống.";
            }

            return RedirectToAction(nameof(Index));
        }

        // Tên chuyên khoa là duy nhất (ràng buộc UNIQUE trong CSDL).
        private async Task KiemTraTrungTen(ChuyenKhoa chuyenKhoa)
        {
            if (string.IsNullOrWhiteSpace(chuyenKhoa.TenChuyenKhoa))
                return;

            chuyenKhoa.TenChuyenKhoa = chuyenKhoa.TenChuyenKhoa.Trim();

            bool daTonTai = await _context.ChuyenKhoas.AnyAsync(x =>
                x.TenChuyenKhoa == chuyenKhoa.TenChuyenKhoa &&
                x.MaChuyenKhoa != chuyenKhoa.MaChuyenKhoa);

            if (daTonTai)
            {
                ModelState.AddModelError(
                    nameof(ChuyenKhoa.TenChuyenKhoa),
                    "Tên chuyên khoa đã tồn tại.");
            }
        }
    }
}