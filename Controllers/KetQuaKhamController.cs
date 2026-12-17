
using System.Data;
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
    public class KetQuaKhamController : Controller
    {
        private readonly ClinicBookContext _context;

        public KetQuaKhamController(ClinicBookContext context)
        {
            _context = context;
        }

        private int GetMaTaiKhoan()
        {
            return int.TryParse(
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                out int id) ? id : 0;
        }

        private async Task<int> GetMaBacSi()
        {
            int maTaiKhoan = GetMaTaiKhoan();

            return await _context.BacSis
                .Where(b => b.MaTaiKhoan == maTaiKhoan)
                .Select(b => b.MaBacSi)
                .FirstOrDefaultAsync();
        }

        private async Task<bool> CoQuyenXem(KetQuaKham ketQua)
        {
            if (User.IsInRole("QuanTriVien") ||
                User.IsInRole("NhanVienTiepNhan"))
                return true;

            if (User.IsInRole("BacSi"))
                return ketQua.MaBacSi == await GetMaBacSi();

            if (User.IsInRole("BenhNhan"))
            {
                int maTaiKhoan = GetMaTaiKhoan();

                return await _context.BenhNhans.AnyAsync(b =>
                    b.MaTaiKhoan == maTaiKhoan &&
                    b.LichHens.Any(l =>
                        l.MaLichHen == ketQua.MaLichHen));
            }

            return false;
        }

        private async Task LoadDropdowns(
            int? maBacSi = null,
            int? maLichHen = null)
        {
            int idBacSi = User.IsInRole("BacSi")
                ? await GetMaBacSi()
                : 0;

            var bacSis = await _context.BacSis
                .Include(b => b.MaTaiKhoanNavigation)
                .Where(b => idBacSi == 0 || b.MaBacSi == idBacSi)
                .OrderBy(b => b.MaTaiKhoanNavigation.HoTen)
                .ToListAsync();

            ViewBag.MaBacSi = new SelectList(
                bacSis.Select(b => new SelectListItem
                {
                    Value = b.MaBacSi.ToString(),
                    Text = b.MaTaiKhoanNavigation.HoTen
                }),
                "Value",
                "Text",
                maBacSi ?? (idBacSi > 0 ? idBacSi : null));

            ViewBag.TenBacSi = bacSis
                .FirstOrDefault(b =>
                    b.MaBacSi == (maBacSi ?? idBacSi))
                ?.MaTaiKhoanNavigation.HoTen ?? "";

            var lichHens = await _context.LichHens
                .Include(l => l.MaBenhNhanNavigation)
                    .ThenInclude(b => b.MaTaiKhoanNavigation)
                .Include(l => l.MaBacSiNavigation)
                    .ThenInclude(b => b.MaTaiKhoanNavigation)
                .Where(l =>
                    l.TrangThai == "DaXacNhan" &&
                    l.KetQuaKham == null &&
                    (idBacSi == 0 || l.MaBacSi == idBacSi))
                .OrderBy(l => l.ThoiGianBatDau)
                .ToListAsync();

            var danhSach = lichHens.Select(l => new SelectListItem
            {
                Value = l.MaLichHen.ToString(),
                Text = $"Lịch #{l.MaLichHen} | " +
                       $"{l.MaBenhNhanNavigation.MaTaiKhoanNavigation.HoTen} | " +
                       $"{l.MaBacSiNavigation.MaTaiKhoanNavigation.HoTen} | " +
                       $"{l.ThoiGianBatDau:dd/MM/yyyy HH:mm}"
            }).ToList();

            ViewBag.MaLichHen = new SelectList(
                danhSach,
                "Value",
                "Text",
                maLichHen);
        }

        private async Task<string> GetThongTinLichHen(int maLichHen)
        {
            var lichHen = await _context.LichHens
                .Include(l => l.MaBenhNhanNavigation)
                    .ThenInclude(b => b.MaTaiKhoanNavigation)
                .Include(l => l.MaBacSiNavigation)
                    .ThenInclude(b => b.MaTaiKhoanNavigation)
                .FirstOrDefaultAsync(l => l.MaLichHen == maLichHen);

            if (lichHen == null)
                return "";

            return $"Lịch #{lichHen.MaLichHen} | " +
                   $"Bệnh nhân: {lichHen.MaBenhNhanNavigation.MaTaiKhoanNavigation.HoTen} | " +
                   $"Bác sĩ: {lichHen.MaBacSiNavigation.MaTaiKhoanNavigation.HoTen} | " +
                   $"Thời gian: {lichHen.ThoiGianBatDau:dd/MM/yyyy HH:mm}";
        }

        // DANH SÁCH KẾT QUẢ KHÁM
        public async Task<IActionResult> Index()
        {
            var query = _context.KetQuaKhams
                .Include(k => k.MaBacSiNavigation)
                    .ThenInclude(b => b.MaTaiKhoanNavigation)
                .Include(k => k.MaLichHenNavigation)
                    .ThenInclude(l => l.MaBenhNhanNavigation)
                        .ThenInclude(b => b.MaTaiKhoanNavigation)
                .AsQueryable();

            if (User.IsInRole("BacSi"))
            {
                int maBacSi = await GetMaBacSi();

                if (maBacSi == 0)
                    return View(new List<KetQuaKham>());

                query = query.Where(k => k.MaBacSi == maBacSi);
            }
            else if (User.IsInRole("BenhNhan"))
            {
                int maTaiKhoan = GetMaTaiKhoan();

                query = query.Where(k =>
                    _context.BenhNhans.Any(b =>
                        b.MaTaiKhoan == maTaiKhoan &&
                        b.LichHens.Any(l =>
                            l.MaLichHen == k.MaLichHen)));
            }
            else if (!User.IsInRole("QuanTriVien") &&
                     !User.IsInRole("NhanVienTiepNhan"))
            {
                return Forbid();
            }

            return View(await query
                .OrderByDescending(k => k.NgayKham)
                .ToListAsync());
        }

        // CHI TIẾT KẾT QUẢ KHÁM
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
                return NotFound();

            var ketQua = await _context.KetQuaKhams
                .Include(k => k.MaBacSiNavigation)
                    .ThenInclude(b => b.MaTaiKhoanNavigation)
                .Include(k => k.MaLichHenNavigation)
                    .ThenInclude(l => l.MaBenhNhanNavigation)
                        .ThenInclude(b => b.MaTaiKhoanNavigation)
                .FirstOrDefaultAsync(k => k.MaKetQua == id);

            if (ketQua == null)
                return NotFound();

            if (!await CoQuyenXem(ketQua))
                return Forbid();

            return View(ketQua);
        }

        // GET: TẠO KẾT QUẢ KHÁM
        [Authorize(Roles = "QuanTriVien,BacSi")]
        public async Task<IActionResult> Create()
        {
            var model = new KetQuaKham();

            if (User.IsInRole("BacSi"))
            {
                int maBacSi = await GetMaBacSi();

                if (maBacSi == 0)
                    return Forbid();

                model.MaBacSi = maBacSi;
            }

            await LoadDropdowns(model.MaBacSi);
            return View(model);
        }

        // POST: TẠO KẾT QUẢ KHÁM
        [HttpPost]
        [Authorize(Roles = "QuanTriVien,BacSi")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("MaLichHen,TrieuChung,KetQua,LoiDan,MaBacSi")]
            KetQuaKham ketQuaKham)
        {
            // Bác sĩ luôn lấy mã từ tài khoản đăng nhập.
            if (User.IsInRole("BacSi"))
            {
                int maBacSi = await GetMaBacSi();

                if (maBacSi == 0)
                    return Forbid();

                ketQuaKham.MaBacSi = maBacSi;

                // Không sử dụng giá trị MaBacSi gửi từ trình duyệt.
                ModelState.Remove(nameof(KetQuaKham.MaBacSi));
            }

            ModelState.Remove(nameof(KetQuaKham.MaBacSiNavigation));
            ModelState.Remove(nameof(KetQuaKham.MaLichHenNavigation));

            if (ketQuaKham.MaLichHen <= 0)
                ModelState.AddModelError(
                    nameof(KetQuaKham.MaLichHen),
                    "Vui lòng chọn lịch hẹn.");

            if (ketQuaKham.MaBacSi <= 0)
                ModelState.AddModelError(
                    nameof(KetQuaKham.MaBacSi),
                    "Vui lòng chọn bác sĩ.");

            if (string.IsNullOrWhiteSpace(ketQuaKham.KetQua))
                ModelState.AddModelError(
                    nameof(KetQuaKham.KetQua),
                    "Vui lòng nhập kết quả khám.");

            // Kiểm tra validation trước khi mở giao dịch.
            if (!ModelState.IsValid)
            {
                await LoadDropdowns(
                    ketQuaKham.MaBacSi,
                    ketQuaKham.MaLichHen);

                return View(ketQuaKham);
            }

            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable);

            try
            {
                var lichHen = await _context.LichHens
                    .FirstOrDefaultAsync(l =>
                        l.MaLichHen == ketQuaKham.MaLichHen);

                if (lichHen == null)
                {
                    ModelState.AddModelError(
                        nameof(KetQuaKham.MaLichHen),
                        "Không tìm thấy lịch hẹn.");
                }
                else if (lichHen.MaBacSi != ketQuaKham.MaBacSi)
                {
                    ModelState.AddModelError(
                        nameof(KetQuaKham.MaLichHen),
                        "Lịch hẹn không thuộc bác sĩ đã chọn.");
                }
                else if (lichHen.TrangThai != "DaXacNhan")
                {
                    ModelState.AddModelError(
                        nameof(KetQuaKham.MaLichHen),
                        "Chỉ được lập kết quả cho lịch hẹn đã xác nhận.");
                }
                else if (lichHen.ThoiGianBatDau > DateTime.Now)
                {
                    ModelState.AddModelError(
                        nameof(KetQuaKham.MaLichHen),
                        "Chưa đến giờ khám, chưa thể lập kết quả.");
                }
                else if (await _context.KetQuaKhams.AnyAsync(
                    k => k.MaLichHen == ketQuaKham.MaLichHen))
                {
                    ModelState.AddModelError(
                        nameof(KetQuaKham.MaLichHen),
                        "Lịch hẹn này đã có kết quả khám.");
                }

                if (!ModelState.IsValid)
                {
                    await transaction.RollbackAsync();

                    await LoadDropdowns(
                        ketQuaKham.MaBacSi,
                        ketQuaKham.MaLichHen);

                    return View(ketQuaKham);
                }

                // Gán thời gian khám tại máy chủ.
                ketQuaKham.NgayKham = DateTime.Now;

                _context.KetQuaKhams.Add(ketQuaKham);

                await _context.SaveChangesAsync();

                // Cập nhật trạng thái lịch hẹn bằng Stored Procedure.
                int maTaiKhoan = GetMaTaiKhoan();

                string trangThaiMoi = "DaKham";
                string ghiChu =
                    "Bác sĩ đã hoàn tất khám và lưu kết quả.";

                FormattableString sql = $@"
                    EXEC dbo.sp_CapNhatTrangThaiLichHen
                        @MaLichHen = {ketQuaKham.MaLichHen},
                        @TrangThaiMoi = {trangThaiMoi},
                        @MaTaiKhoan = {maTaiKhoan},
                        @GhiChu = {ghiChu}";

                await _context.Database.ExecuteSqlInterpolatedAsync(sql);

                await transaction.CommitAsync();

                TempData["Success"] =
                    "Lưu kết quả khám thành công. Lịch hẹn đã chuyển sang Đã khám.";

                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                try
                {
                    await transaction.RollbackAsync();
                }
                catch
                {
                    // Giao dịch có thể đã được SQL Server rollback.
                }

                // Chi tiết lỗi chỉ ghi log; chỉ hiển thị thông báo nghiệp vụ của stored procedure.
                HttpContext.RequestServices
                    .GetRequiredService<ILogger<KetQuaKhamController>>()
                    .LogError(ex, "Lỗi lưu kết quả khám.");

                ModelState.AddModelError(
                    "",
                    ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException loiSql &&
                    loiSql.Number >= 50000
                        ? loiSql.Message
                        : "Không thể lưu kết quả khám. Vui lòng thử lại hoặc liên hệ quản trị viên.");
            }

            await LoadDropdowns(
                ketQuaKham.MaBacSi,
                ketQuaKham.MaLichHen);

            return View(ketQuaKham);
        }

        // GET: CHỈNH SỬA KẾT QUẢ KHÁM
        [Authorize(Roles = "QuanTriVien,BacSi")]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
                return NotFound();

            var ketQua = await _context.KetQuaKhams
                .FirstOrDefaultAsync(k => k.MaKetQua == id);

            if (ketQua == null)
                return NotFound();

            if (User.IsInRole("BacSi") &&
                ketQua.MaBacSi != await GetMaBacSi())
                return Forbid();

            ViewBag.ThongTinLichHen =
                await GetThongTinLichHen(ketQua.MaLichHen);

            ViewBag.TenBacSi = await _context.BacSis
                .Where(b => b.MaBacSi == ketQua.MaBacSi)
                .Select(b => b.MaTaiKhoanNavigation.HoTen)
                .FirstOrDefaultAsync();

            return View(ketQua);
        }

        // POST: CHỈNH SỬA KẾT QUẢ KHÁM
        [HttpPost]
        [Authorize(Roles = "QuanTriVien,BacSi")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            [Bind("MaKetQua,TrieuChung,KetQua,LoiDan,NgayKham")]
            KetQuaKham input)
        {
            if (id != input.MaKetQua)
                return NotFound();

            var ketQua = await _context.KetQuaKhams
                .FirstOrDefaultAsync(k => k.MaKetQua == id);

            if (ketQua == null)
                return NotFound();

            if (User.IsInRole("BacSi") &&
                ketQua.MaBacSi != await GetMaBacSi())
                return Forbid();

            ModelState.Remove(nameof(KetQuaKham.MaBacSi));
            ModelState.Remove(nameof(KetQuaKham.MaLichHen));
            ModelState.Remove(nameof(KetQuaKham.MaBacSiNavigation));
            ModelState.Remove(nameof(KetQuaKham.MaLichHenNavigation));

            if (ModelState.IsValid)
            {
                ketQua.TrieuChung = input.TrieuChung;
                ketQua.KetQua = input.KetQua;
                ketQua.LoiDan = input.LoiDan;

                if (input.NgayKham != default)
                    ketQua.NgayKham = input.NgayKham;

                await _context.SaveChangesAsync();

                TempData["Success"] =
                    "Cập nhật kết quả khám thành công.";

                return RedirectToAction(nameof(Index));
            }

            ViewBag.ThongTinLichHen =
                await GetThongTinLichHen(ketQua.MaLichHen);

            ViewBag.TenBacSi = await _context.BacSis
                .Where(b => b.MaBacSi == ketQua.MaBacSi)
                .Select(b => b.MaTaiKhoanNavigation.HoTen)
                .FirstOrDefaultAsync();

            input.MaLichHen = ketQua.MaLichHen;
            input.MaBacSi = ketQua.MaBacSi;

            return View(input);
        }

        // GET: XÓA KẾT QUẢ KHÁM
        [Authorize(Roles = "QuanTriVien,BacSi")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
                return NotFound();

            var ketQua = await _context.KetQuaKhams
                .Include(k => k.MaBacSiNavigation)
                    .ThenInclude(b => b.MaTaiKhoanNavigation)
                .Include(k => k.MaLichHenNavigation)
                .FirstOrDefaultAsync(k => k.MaKetQua == id);

            if (ketQua == null)
                return NotFound();

            if (User.IsInRole("BacSi") &&
                ketQua.MaBacSi != await GetMaBacSi())
                return Forbid();

            return View(ketQua);
        }

        // POST: XÓA KẾT QUẢ KHÁM
        [HttpPost, ActionName("Delete")]
        [Authorize(Roles = "QuanTriVien,BacSi")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var ketQua = await _context.KetQuaKhams
                .FirstOrDefaultAsync(k => k.MaKetQua == id);

            if (ketQua == null)
                return NotFound();

            if (User.IsInRole("BacSi") &&
                ketQua.MaBacSi != await GetMaBacSi())
                return Forbid();

            _context.KetQuaKhams.Remove(ketQua);

            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã xóa kết quả khám.";

            return RedirectToAction(nameof(Index));
        }
    }
}

