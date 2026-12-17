
using System.Security.Claims;
using ClinicBook.Data;
using ClinicBook.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace ClinicBook.Controllers
{
    [Authorize]
    public class NgayNghiController : Controller
    {
        private readonly ClinicBookContext _context;

        public NgayNghiController(ClinicBookContext context)
        {
            _context = context;
        }

        private int GetMaTaiKhoan()
        {
            return int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        }

        private bool LaBacSi()
        {
            return User.IsInRole("BacSi");
        }

        private async Task<int?> GetMaBacSiCuaTaiKhoan()
        {
            int maTaiKhoan = GetMaTaiKhoan();

            var bacSi = await _context.BacSis
                .FirstOrDefaultAsync(b => b.MaTaiKhoan == maTaiKhoan);

            return bacSi?.MaBacSi;
        }

        private void BoQuaKiemTraNavigation()
        {
            ModelState.Remove(nameof(NgayNghi.MaBacSiNavigation));
        }

        private void KiemTraThoiGian(NgayNghi ngayNghi)
        {
            if (ngayNghi.GioBatDau.HasValue != ngayNghi.GioKetThuc.HasValue)
            {
                ModelState.AddModelError(
                    nameof(ngayNghi.GioKetThuc),
                    "Phải nhập cả giờ bắt đầu và giờ kết thúc, hoặc để trống cả hai nếu nghỉ cả ngày.");
            }

            if (ngayNghi.GioBatDau.HasValue &&
                ngayNghi.GioKetThuc.HasValue &&
                ngayNghi.GioKetThuc.Value <= ngayNghi.GioBatDau.Value)
            {
                ModelState.AddModelError(
                    nameof(ngayNghi.GioKetThuc),
                    "Giờ kết thúc phải lớn hơn giờ bắt đầu.");
            }
        }

        // Không cho khai báo nghỉ khi còn lịch hẹn chưa xử lý trong khoảng nghỉ.
        private async Task KiemTraTrungLichHen(NgayNghi ngayNghi)
        {
            // Để trống giờ nghĩa là nghỉ cả ngày.
            DateTime batDau = ngayNghi.NgayNghi1.ToDateTime(
                ngayNghi.GioBatDau ?? TimeOnly.MinValue);

            DateTime ketThuc = ngayNghi.GioKetThuc.HasValue
                ? ngayNghi.NgayNghi1.ToDateTime(ngayNghi.GioKetThuc.Value)
                : ngayNghi.NgayNghi1.AddDays(1).ToDateTime(TimeOnly.MinValue);

            var lichTrung = await _context.LichHens
                .Where(l =>
                    l.MaBacSi == ngayNghi.MaBacSi &&
                    (l.TrangThai == "ChoXacNhan" ||
                     l.TrangThai == "DaXacNhan") &&
                    l.ThoiGianBatDau < ketThuc &&
                    l.ThoiGianKetThuc > batDau)
                .OrderBy(l => l.ThoiGianBatDau)
                .Select(l => new { l.MaLichHen, l.ThoiGianBatDau })
                .ToListAsync();

            if (lichTrung.Count == 0)
                return;

            string danhSach = string.Join(", ", lichTrung.Select(l =>
                $"#{l.MaLichHen} ({l.ThoiGianBatDau:HH:mm dd/MM/yyyy})"));

            ModelState.AddModelError(
                "",
                $"Bác sĩ còn {lichTrung.Count} lịch hẹn trong thời gian nghỉ: {danhSach}. " +
                "Vui lòng đổi hoặc hủy các lịch này trước khi khai báo ngày nghỉ.");
        }

        [Authorize(Roles = "QuanTriVien,NhanVienTiepNhan,BacSi")]
        public async Task<IActionResult> Index(string? search, int page = 1)
        {
            const int pageSize = 10;

            var query = _context.NgayNghis
                .Include(n => n.MaBacSiNavigation)
                    .ThenInclude(b => b.MaTaiKhoanNavigation)
                .AsQueryable();

            if (LaBacSi())
            {
                var maBacSi = await GetMaBacSiCuaTaiKhoan();

                if (maBacSi == null)
                    return Forbid();

                query = query.Where(n => n.MaBacSi == maBacSi);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();

                query = query.Where(n =>
                    (n.LyDo != null && n.LyDo.Contains(search)) ||
                    (n.MaBacSiNavigation.MaTaiKhoanNavigation != null &&
                     n.MaBacSiNavigation.MaTaiKhoanNavigation.HoTen != null &&
                     n.MaBacSiNavigation.MaTaiKhoanNavigation.HoTen.Contains(search)));
            }

            int totalItems = await query.CountAsync();
            int totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);

            page = totalPages > 0
                ? Math.Clamp(page, 1, totalPages)
                : 1;

            var danhSach = await query
                .OrderBy(n => n.NgayNghi1)
                .ThenBy(n => n.GioBatDau)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.Search = search;
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalItems = totalItems;

            return View(danhSach);
        }

        [Authorize(Roles = "QuanTriVien,NhanVienTiepNhan,BacSi")]
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
                return NotFound();

            var ngayNghi = await _context.NgayNghis
                .Include(n => n.MaBacSiNavigation)
                    .ThenInclude(b => b.MaTaiKhoanNavigation)
                .FirstOrDefaultAsync(n => n.MaNgayNghi == id);

            if (ngayNghi == null)
                return NotFound();

            if (LaBacSi())
            {
                var maBacSi = await GetMaBacSiCuaTaiKhoan();

                if (maBacSi == null || ngayNghi.MaBacSi != maBacSi)
                    return Forbid();
            }

            return View(ngayNghi);
        }

        [Authorize(Roles = "QuanTriVien,BacSi")]
        public async Task<IActionResult> Create()
        {
            int? maBacSi = null;

            if (LaBacSi())
            {
                maBacSi = await GetMaBacSiCuaTaiKhoan();

                if (maBacSi == null)
                    return Forbid();
            }

            await LoadDropdowns(maBacSi, LaBacSi());

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "QuanTriVien,BacSi")]
        public async Task<IActionResult> Create(
            [Bind("MaNgayNghi,MaBacSi,NgayNghi1,GioBatDau,GioKetThuc,LyDo,NgayTao")]
            NgayNghi ngayNghi)
        {
            if (LaBacSi())
            {
                var maBacSi = await GetMaBacSiCuaTaiKhoan();

                if (maBacSi == null)
                    return Forbid();

                ngayNghi.MaBacSi = maBacSi.Value;
            }

            // Không yêu cầu form gửi đối tượng điều hướng MaBacSiNavigation.
            BoQuaKiemTraNavigation();
            KiemTraThoiGian(ngayNghi);

            if (ModelState.IsValid)
                await KiemTraTrungLichHen(ngayNghi);

            if (ModelState.IsValid)
            {
                ngayNghi.NgayTao = DateTime.Now;

                _context.NgayNghis.Add(ngayNghi);
                await _context.SaveChangesAsync();

                TempData["Success"] = "Thêm ngày nghỉ thành công.";
                return RedirectToAction(nameof(Index));
            }

            await LoadDropdowns(ngayNghi.MaBacSi, LaBacSi());
            return View(ngayNghi);
        }

        [Authorize(Roles = "QuanTriVien,BacSi")]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
                return NotFound();

            var ngayNghi = await _context.NgayNghis.FindAsync(id);

            if (ngayNghi == null)
                return NotFound();

            if (LaBacSi())
            {
                var maBacSi = await GetMaBacSiCuaTaiKhoan();

                if (maBacSi == null || ngayNghi.MaBacSi != maBacSi)
                    return Forbid();
            }

            await LoadDropdowns(ngayNghi.MaBacSi, LaBacSi());
            return View(ngayNghi);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "QuanTriVien,BacSi")]
        public async Task<IActionResult> Edit(
            int id,
            [Bind("MaNgayNghi,MaBacSi,NgayNghi1,GioBatDau,GioKetThuc,LyDo,NgayTao")]
            NgayNghi model)
        {
            if (id != model.MaNgayNghi)
                return NotFound();

            var ngayNghi = await _context.NgayNghis.FindAsync(id);

            if (ngayNghi == null)
                return NotFound();

            if (LaBacSi())
            {
                var maBacSi = await GetMaBacSiCuaTaiKhoan();

                if (maBacSi == null || ngayNghi.MaBacSi != maBacSi)
                    return Forbid();

                model.MaBacSi = maBacSi.Value;
            }

            BoQuaKiemTraNavigation();
            KiemTraThoiGian(model);

            // Chỉ kiểm tra lại khi bác sĩ hoặc thời gian nghỉ thay đổi.
            bool doiThoiGian =
                ngayNghi.MaBacSi != model.MaBacSi ||
                ngayNghi.NgayNghi1 != model.NgayNghi1 ||
                ngayNghi.GioBatDau != model.GioBatDau ||
                ngayNghi.GioKetThuc != model.GioKetThuc;

            if (ModelState.IsValid && doiThoiGian)
                await KiemTraTrungLichHen(model);

            if (!ModelState.IsValid)
            {
                await LoadDropdowns(model.MaBacSi, LaBacSi());
                return View(model);
            }

            ngayNghi.MaBacSi = model.MaBacSi;
            ngayNghi.NgayNghi1 = model.NgayNghi1;
            ngayNghi.GioBatDau = model.GioBatDau;
            ngayNghi.GioKetThuc = model.GioKetThuc;
            ngayNghi.LyDo = model.LyDo;

            await _context.SaveChangesAsync();

            TempData["Success"] = "Cập nhật ngày nghỉ thành công.";
            return RedirectToAction(nameof(Index));
        }

        [Authorize(Roles = "QuanTriVien,BacSi")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
                return NotFound();

            var ngayNghi = await _context.NgayNghis
                .Include(n => n.MaBacSiNavigation)
                    .ThenInclude(b => b.MaTaiKhoanNavigation)
                .FirstOrDefaultAsync(n => n.MaNgayNghi == id);

            if (ngayNghi == null)
                return NotFound();

            if (LaBacSi())
            {
                var maBacSi = await GetMaBacSiCuaTaiKhoan();

                if (maBacSi == null || ngayNghi.MaBacSi != maBacSi)
                    return Forbid();
            }

            return View(ngayNghi);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "QuanTriVien,BacSi")]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var ngayNghi = await _context.NgayNghis.FindAsync(id);

            if (ngayNghi == null)
                return NotFound();

            if (LaBacSi())
            {
                var maBacSi = await GetMaBacSiCuaTaiKhoan();

                if (maBacSi == null || ngayNghi.MaBacSi != maBacSi)
                    return Forbid();
            }

            _context.NgayNghis.Remove(ngayNghi);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Xóa ngày nghỉ thành công.";
            return RedirectToAction(nameof(Index));
        }

        private async Task LoadDropdowns(
            int? maBacSi = null,
            bool chiBacSiHienTai = false)
        {
            var query = _context.BacSis
                .Include(b => b.MaTaiKhoanNavigation)
                .AsQueryable();

            if (chiBacSiHienTai && maBacSi.HasValue)
            {
                query = query.Where(b => b.MaBacSi == maBacSi.Value);
            }

            var danhSach = await query
                .Select(b => new
                {
                    b.MaBacSi,
                    TenHienThi = b.MaTaiKhoanNavigation != null
                        ? b.MaTaiKhoanNavigation.HoTen
                        : "Bác sĩ " + b.MaBacSi
                })
                .ToListAsync();

            ViewData["MaBacSi"] = new SelectList(
                danhSach,
                "MaBacSi",
                "TenHienThi",
                maBacSi);
        }
    }
}
