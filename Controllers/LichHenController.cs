using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using ClinicBook.Data;
using ClinicBook.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ClinicBook.Controllers
{
    [Authorize]
    public class LichHenController : Controller
    {
        private readonly ClinicBookContext _context;
        private readonly ILogger<LichHenController> _logger;
        private readonly IWebHostEnvironment _env;

        public LichHenController(
            ClinicBookContext context,
            ILogger<LichHenController> logger,
            IWebHostEnvironment env)
        {
            _context = context;
            _logger = logger;
            _env = env;
        }

        private bool TryGetMaTaiKhoan(out int maTaiKhoan)
        {
            return int.TryParse(
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                out maTaiKhoan);
        }

        private int GetMaTaiKhoan()
        {
            if (!TryGetMaTaiKhoan(out int maTaiKhoan))
            {
                throw new UnauthorizedAccessException(
                    "Không xác định được tài khoản đăng nhập.");
            }

            return maTaiKhoan;
        }

        private string LayThongBaoLoi(Exception ex, string thongBaoMacDinh)
        {
            // Chi tiết lỗi chỉ ghi vào log, không hiển thị cho người dùng.
            _logger.LogError(ex, "Lỗi xử lý lịch hẹn.");

            // Chỉ hiển thị thông báo nghiệp vụ do stored procedure chủ động THROW (mã >= 50000).
            if (ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException loiSql &&
                loiSql.Number >= 50000)
            {
                return loiSql.Message;
            }

            return thongBaoMacDinh;
        }

        private async Task<bool> CoQuyenXem(LichHen lichHen)
        {
            if (User.IsInRole("QuanTriVien") ||
                User.IsInRole("NhanVienTiepNhan"))
            {
                return true;
            }

            if (!TryGetMaTaiKhoan(out int maTaiKhoan))
                return false;

            if (User.IsInRole("BenhNhan"))
            {
                return await _context.BenhNhans.AnyAsync(
                    b => b.MaTaiKhoan == maTaiKhoan &&
                         b.MaBenhNhan == lichHen.MaBenhNhan);
            }

            if (User.IsInRole("BacSi"))
            {
                return await _context.BacSis.AnyAsync(
                    b => b.MaTaiKhoan == maTaiKhoan &&
                         b.MaBacSi == lichHen.MaBacSi);
            }

            return false;
        }

        // =====================================================
        // DANH SACH - TIM KIEM - LOC - PHAN TRANG
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> Index(
            string? tuKhoa,
            DateTime? tuNgay,
            DateTime? denNgay,
            int? maBacSi,
            int? maChuyenKhoa,
            string? trangThai,
            int page = 1)
        {
            const int pageSize = 10;

            var query = _context.LichHens
                .AsNoTracking()
                .Include(l => l.MaBacSiNavigation)
                    .ThenInclude(b => b.MaTaiKhoanNavigation)
                .Include(l => l.MaBenhNhanNavigation)
                    .ThenInclude(b => b.MaTaiKhoanNavigation)
                .Include(l => l.MaPhongKhamNavigation)
                .AsQueryable();

            // Bệnh nhân chỉ xem lịch của mình.
            if (User.IsInRole("BenhNhan"))
            {
                int maTaiKhoan = GetMaTaiKhoan();

                var benhNhan = await _context.BenhNhans
                    .FirstOrDefaultAsync(
                        b => b.MaTaiKhoan == maTaiKhoan);

                if (benhNhan == null)
                    query = query.Where(l => false);
                else
                    query = query.Where(
                        l => l.MaBenhNhan == benhNhan.MaBenhNhan);
            }
            // Bác sĩ chỉ xem lịch của mình.
            else if (User.IsInRole("BacSi"))
            {
                int maTaiKhoan = GetMaTaiKhoan();

                var bacSi = await _context.BacSis
                    .FirstOrDefaultAsync(
                        b => b.MaTaiKhoan == maTaiKhoan);

                if (bacSi == null)
                    query = query.Where(l => false);
                else
                    query = query.Where(
                        l => l.MaBacSi == bacSi.MaBacSi);
            }
            else if (!User.IsInRole("QuanTriVien") &&
                     !User.IsInRole("NhanVienTiepNhan"))
            {
                return Forbid();
            }

            if (!string.IsNullOrWhiteSpace(tuKhoa))
            {
                tuKhoa = tuKhoa.Trim();

                query = query.Where(l =>
                    l.MaBenhNhanNavigation.MaTaiKhoanNavigation.HoTen.Contains(tuKhoa) ||
                    l.MaBacSiNavigation.MaTaiKhoanNavigation.HoTen.Contains(tuKhoa) ||
                    (l.LyDoKham != null &&
                     l.LyDoKham.Contains(tuKhoa)) ||
                    (l.MaBenhNhanNavigation.MaTaiKhoanNavigation.SoDienThoai != null &&
                     l.MaBenhNhanNavigation.MaTaiKhoanNavigation.SoDienThoai.Contains(tuKhoa)));
            }

            if (tuNgay.HasValue)
            {
                query = query.Where(
                    l => l.ThoiGianBatDau >= tuNgay.Value.Date);
            }

            if (denNgay.HasValue)
            {
                DateTime ngaySauDenNgay =
                    denNgay.Value.Date.AddDays(1);

                query = query.Where(
                    l => l.ThoiGianBatDau < ngaySauDenNgay);
            }

            if (maBacSi.HasValue)
            {
                query = query.Where(
                    l => l.MaBacSi == maBacSi.Value);
            }

            if (maChuyenKhoa.HasValue)
            {
                query = query.Where(l =>
                    l.MaBacSiNavigation.BacSiChuyenKhoas.Any(
                        ck => ck.MaChuyenKhoa == maChuyenKhoa.Value));
            }

            if (!string.IsNullOrWhiteSpace(trangThai))
            {
                query = query.Where(
                    l => l.TrangThai == trangThai);
            }

            int tongSoLichHen = await query.CountAsync();

            int tongSoTrang = (int)Math.Ceiling(
                tongSoLichHen / (double)pageSize);

            page = tongSoTrang > 0
                ? Math.Clamp(page, 1, tongSoTrang)
                : 1;

            var danhSach = await query
                .OrderByDescending(l => l.ThoiGianBatDau)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.TuKhoa = tuKhoa;
            ViewBag.TuNgay = tuNgay?.ToString("yyyy-MM-dd");
            ViewBag.DenNgay = denNgay?.ToString("yyyy-MM-dd");
            ViewBag.MaBacSi = maBacSi;
            ViewBag.MaChuyenKhoa = maChuyenKhoa;
            ViewBag.TrangThai = trangThai;
            ViewBag.TrangHienTai = page;
            ViewBag.TongSoTrang = tongSoTrang;
            ViewBag.TongSoLichHen = tongSoLichHen;

            ViewBag.DanhSachBacSi = new SelectList(
                await _context.BacSis
                    .Include(b => b.MaTaiKhoanNavigation)
                    .OrderBy(b => b.MaTaiKhoanNavigation.HoTen)
                    .Select(b => new
                    {
                        b.MaBacSi,
                        TenBacSi = b.MaTaiKhoanNavigation.HoTen
                    })
                    .ToListAsync(),
                "MaBacSi",
                "TenBacSi",
                maBacSi);

            ViewBag.DanhSachChuyenKhoa = new SelectList(
                await _context.ChuyenKhoas
                    .OrderBy(c => c.TenChuyenKhoa)
                    .ToListAsync(),
                "MaChuyenKhoa",
                "TenChuyenKhoa",
                maChuyenKhoa);

            return View(danhSach);
        }

        // =====================================================
        // CAP NHAT TRANG THAI - STORED PROCEDURE
        // =====================================================

        [HttpPost]
        [Authorize(Roles = "QuanTriVien,NhanVienTiepNhan")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CapNhatTrangThaiAjax(
            int id,
            string trangThaiMoi,
            string? ghiChu)
        {
            if (string.IsNullOrWhiteSpace(trangThaiMoi))
            {
                return BadRequest(new
                {
                    thanhCong = false,
                    thongBao = "Vui lòng chọn trạng thái."
                });
            }

            var lichHen = await _context.LichHens
                .AsNoTracking()
                .FirstOrDefaultAsync(l => l.MaLichHen == id);

            if (lichHen == null)
            {
                return NotFound(new
                {
                    thanhCong = false,
                    thongBao = "Không tìm thấy lịch hẹn."
                });
            }

            bool chuyenTrangThaiHopLe =
                (lichHen.TrangThai == "ChoXacNhan" &&
                    (trangThaiMoi == "DaXacNhan" ||
                     trangThaiMoi == "DaHuy"))
                ||
                (lichHen.TrangThai == "DaXacNhan" &&
                    trangThaiMoi == "DaHuy");
            if (!chuyenTrangThaiHopLe)
            {
                return BadRequest(new
                {
                    thanhCong = false,
                    thongBao = "Không thể chuyển từ trạng thái hiện tại sang trạng thái đã chọn."
                });
            }

            if (ghiChu?.Length > 500)
            {
                return BadRequest(new
                {
                    thanhCong = false,
                    thongBao = "Ghi chú không được vượt quá 500 ký tự."
                });
            }

            try
            {
                int maTaiKhoan = GetMaTaiKhoan();

                FormattableString sql =
                    $"EXEC dbo.sp_CapNhatTrangThaiLichHen @MaLichHen={id}, @TrangThaiMoi={trangThaiMoi}, @MaTaiKhoan={maTaiKhoan}, @GhiChu={ghiChu}";

                await _context.Database.ExecuteSqlInterpolatedAsync(sql);

                return Json(new
                {
                    thanhCong = true,
                    thongBao = "Cập nhật trạng thái thành công.",
                    trangThaiMoi
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new
                {
                    thanhCong = false,
                    thongBao = LayThongBaoLoi(
                        ex,
                        "Không thể cập nhật trạng thái lịch hẹn.")
                });
            }
        }

        // =====================================================
        // CHI TIET
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
                return NotFound();

            var lichHen = await _context.LichHens
                .AsNoTracking()
                .Include(l => l.MaBacSiNavigation)
                    .ThenInclude(b => b.MaTaiKhoanNavigation)
                .Include(l => l.MaBenhNhanNavigation)
                    .ThenInclude(b => b.MaTaiKhoanNavigation)
                .Include(l => l.MaPhongKhamNavigation)
                .FirstOrDefaultAsync(l => l.MaLichHen == id);

            if (lichHen == null)
                return NotFound();

            if (!await CoQuyenXem(lichHen))
                return Forbid();

            return View(lichHen);
        }

        // =====================================================
        // BENH NHAN TU DAT LICH
        // =====================================================

        [Authorize(Roles = "BenhNhan")]
        [HttpGet]
        public async Task<IActionResult> DatLich()
        {
            await LoadBacSiDatLich();
            return View();
        }

        // Lấy khung giờ trực tiếp từ sp_SinhKhungGioTrong.
        [HttpGet]
        [Authorize(Roles = "BenhNhan,NhanVienTiepNhan,QuanTriVien")]
        public async Task<IActionResult> GetKhungGioTrong(
            int maBacSi,
            DateTime ngay)
        {
            if (ngay.Date < DateTime.Today)
                return Json(new List<object>());

            bool bacSiHopLe = await _context.BacSis.AnyAsync(
                b => b.MaBacSi == maBacSi && b.TrangThai);

            if (!bacSiHopLe)
                return Json(new List<object>());

            try
            {
                var khungGio = await LayKhungGioTrong(
                    maBacSi,
                    ngay.Date);

                return Json(khungGio.Select(k => new
                {
                    start = k.BatDau.ToString("yyyy-MM-ddTHH:mm:ss"),
                    end = k.KetThuc.ToString("yyyy-MM-ddTHH:mm:ss"),
                    label = k.BatDau.ToString("HH:mm") +
                            " - " +
                            k.KetThuc.ToString("HH:mm")
                }));
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi lấy khung giờ trống của bác sĩ {MaBacSi}, ngày {Ngay}.",
                    maBacSi,
                    ngay);

                return StatusCode(500, new
                {
                    thanhCong = false,
                    thongBao = "Không thể tải khung giờ trống."
                });
            }
        }

        [HttpPost]
        [Authorize(Roles = "BenhNhan")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DatLich(
            int maBacSi,
            DateTime thoiGianBatDau,
            string? lyDoKham,
            string? ghiChu)
        {
            int maTaiKhoan = GetMaTaiKhoan();

            var benhNhan = await _context.BenhNhans
                .FirstOrDefaultAsync(
                    b => b.MaTaiKhoan == maTaiKhoan);

            if (benhNhan == null)
            {
                TempData["ErrorMessage"] =
                    "Tài khoản chưa có hồ sơ bệnh nhân. Vui lòng liên hệ nhân viên tiếp nhận.";

                return RedirectToAction(nameof(DatLich));
            }

            var bacSi = await _context.BacSis
                .FirstOrDefaultAsync(
                    b => b.MaBacSi == maBacSi && b.TrangThai);

            if (bacSi == null)
            {
                TempData["ErrorMessage"] =
                    "Bác sĩ không tồn tại hoặc đang ngừng hoạt động.";

                return RedirectToAction(nameof(DatLich));
            }

            if (thoiGianBatDau <= DateTime.Now)
            {
                TempData["ErrorMessage"] =
                    "Vui lòng chọn thời gian trong tương lai.";

                return RedirectToAction(nameof(DatLich));
            }

            if (bacSi.MaPhongKham <= 0)
            {
                TempData["ErrorMessage"] =
                    "Bác sĩ chưa được phân công phòng khám.";

                return RedirectToAction(nameof(DatLich));
            }

            if (lyDoKham?.Length > 500 || ghiChu?.Length > 500)
            {
                TempData["ErrorMessage"] =
                    "Lý do khám và ghi chú không được vượt quá 500 ký tự.";

                return RedirectToAction(nameof(DatLich));
            }

            try
            {
                // Lấy khung giờ mới nhất từ stored procedure.
                var khungGio = await LayKhungGioTrong(
                    maBacSi,
                    thoiGianBatDau.Date);

                var khungDuocChon = khungGio.FirstOrDefault(
                    k => k.BatDau == thoiGianBatDau);

                if (khungDuocChon == null)
                {
                    TempData["ErrorMessage"] =
                        "Khung giờ vừa chọn không còn trống hoặc không hợp lệ. Vui lòng chọn giờ khác.";

                    return RedirectToAction(nameof(DatLich));
                }

                // Stored procedure tự kiểm tra lại ca làm, ngày nghỉ,
                // lịch đã đặt và khóa chống đặt trùng trong transaction.
                FormattableString sql = $@"
                    EXEC dbo.sp_DatLichKham
                        @MaBenhNhan={benhNhan.MaBenhNhan},
                        @MaBacSi={bacSi.MaBacSi},
                        @MaPhongKham={bacSi.MaPhongKham},
                        @ThoiGianBatDau={khungDuocChon.BatDau},
                        @ThoiGianKetThuc={khungDuocChon.KetThuc},
                        @LyDoKham={lyDoKham},
                        @GhiChu={ghiChu},
                        @MaTaiKhoan={maTaiKhoan}";

                await _context.Database.ExecuteSqlInterpolatedAsync(sql);

                TempData["SuccessMessage"] =
                    "Đặt lịch khám thành công. Vui lòng chờ xác nhận.";

                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = LayThongBaoLoi(
                    ex,
                    "Không thể đặt lịch. Khung giờ có thể vừa được người khác đặt hoặc không còn hợp lệ.");

                return RedirectToAction(nameof(DatLich));
            }
        }

        private async Task LoadBacSiDatLich()
        {
            var bacSis = await _context.BacSis
                .Include(b => b.MaTaiKhoanNavigation)
                .Where(b => b.TrangThai)
                .OrderBy(b => b.MaTaiKhoanNavigation.HoTen)
                .ToListAsync();

            ViewBag.BacSis = bacSis.Select(b => new SelectListItem
            {
                Value = b.MaBacSi.ToString(),
                Text = "BS. " + b.MaTaiKhoanNavigation.HoTen +
                       (string.IsNullOrWhiteSpace(b.HocVi)
                           ? ""
                           : " - " + b.HocVi)
            }).ToList();
        }

        // =====================================================
        // LAY KHUNG GIO TU STORED PROCEDURE
        // =====================================================

        private class KhungGio
        {
            public DateTime BatDau { get; set; }
            public DateTime KetThuc { get; set; }
        }

        private async Task<List<KhungGio>> LayKhungGioTrong(
            int maBacSi,
            DateTime ngay)
        {
            var ketQua = new List<KhungGio>();

            var connection = _context.Database.GetDbConnection();

            bool canDongKetNoi =
                connection.State != ConnectionState.Open;

            try
            {
                if (canDongKetNoi)
                    await connection.OpenAsync();

                await using var command = connection.CreateCommand();

                command.CommandText = "dbo.sp_SinhKhungGioTrong";
                command.CommandType = CommandType.StoredProcedure;

                var parameterBacSi = command.CreateParameter();
                parameterBacSi.ParameterName = "@MaBacSi";
                parameterBacSi.DbType = DbType.Int32;
                parameterBacSi.Value = maBacSi;
                command.Parameters.Add(parameterBacSi);

                var parameterNgay = command.CreateParameter();
                parameterNgay.ParameterName = "@Ngay";
                parameterNgay.DbType = DbType.Date;
                parameterNgay.Value = ngay.Date;
                command.Parameters.Add(parameterNgay);

                await using var reader =
                    await command.ExecuteReaderAsync();

                int ordinalBatDau =
                    reader.GetOrdinal("ThoiGianBatDau");

                int ordinalKetThuc =
                    reader.GetOrdinal("ThoiGianKetThuc");

                while (await reader.ReadAsync())
                {
                    DateTime batDau =
                        reader.GetDateTime(ordinalBatDau);

                    DateTime ketThuc =
                        reader.GetDateTime(ordinalKetThuc);

                    if (batDau > DateTime.Now)
                    {
                        ketQua.Add(new KhungGio
                        {
                            BatDau = batDau,
                            KetThuc = ketThuc
                        });
                    }
                }
            }
            finally
            {
                if (canDongKetNoi)
                    await connection.CloseAsync();
            }

            return ketQua
                .OrderBy(k => k.BatDau)
                .ToList();
        }

        // =====================================================
        // NHAN VIEN / QUAN TRI TAO LICH
        // =====================================================

        [Authorize(Roles = "QuanTriVien,NhanVienTiepNhan")]
        [HttpGet]
        public IActionResult Create()
        {
            LoadDropdowns();

            return View(new LichHen
            {
                TrangThai = "ChoXacNhan",
                ThoiGianBatDau = DateTime.Now.AddHours(1),
                ThoiGianKetThuc = DateTime.Now.AddHours(2)
            });
        }

        [HttpPost]
        [Authorize(Roles = "QuanTriVien,NhanVienTiepNhan")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("MaBenhNhan,MaBacSi,MaPhongKham,ThoiGianBatDau,ThoiGianKetThuc,LyDoKham,GhiChu")]
            LichHen lichHen)
        {
            ModelState.Remove(nameof(LichHen.TrangThai));
            ModelState.Remove(nameof(LichHen.NgayDat));
            ModelState.Remove(nameof(LichHen.NgayCapNhat));
            ModelState.Remove(nameof(LichHen.MaBacSiNavigation));
            ModelState.Remove(nameof(LichHen.MaBenhNhanNavigation));
            ModelState.Remove(nameof(LichHen.MaPhongKhamNavigation));

            if (lichHen.ThoiGianBatDau <= DateTime.Now)
            {
                ModelState.AddModelError(
                    nameof(LichHen.ThoiGianBatDau),
                    "Thời gian bắt đầu phải ở tương lai.");
            }

            if (lichHen.ThoiGianKetThuc <= lichHen.ThoiGianBatDau)
            {
                ModelState.AddModelError(
                    nameof(LichHen.ThoiGianKetThuc),
                    "Thời gian kết thúc phải sau thời gian bắt đầu.");
            }

            if (lyDoKhamQuaDai(lichHen.LyDoKham))
            {
                ModelState.AddModelError(
                    nameof(LichHen.LyDoKham),
                    "Lý do khám không được vượt quá 500 ký tự.");
            }

            if (lyDoKhamQuaDai(lichHen.GhiChu))
            {
                ModelState.AddModelError(
                    nameof(LichHen.GhiChu),
                    "Ghi chú không được vượt quá 500 ký tự.");
            }

            if (ModelState.IsValid)
            {
                try
                {
                    int maTaiKhoan = GetMaTaiKhoan();

                    FormattableString sql = $@"
                        EXEC dbo.sp_DatLichKham
                            @MaBenhNhan={lichHen.MaBenhNhan},
                            @MaBacSi={lichHen.MaBacSi},
                            @MaPhongKham={lichHen.MaPhongKham},
                            @ThoiGianBatDau={lichHen.ThoiGianBatDau},
                            @ThoiGianKetThuc={lichHen.ThoiGianKetThuc},
                            @LyDoKham={lichHen.LyDoKham},
                            @GhiChu={lichHen.GhiChu},
                            @MaTaiKhoan={maTaiKhoan}";

                    await _context.Database.ExecuteSqlInterpolatedAsync(sql);

                    TempData["SuccessMessage"] =
                        "Tạo lịch hẹn thành công.";

                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError(
                        string.Empty,
                        LayThongBaoLoi(
                            ex,
                            "Không thể tạo lịch hẹn. Vui lòng kiểm tra bệnh nhân, bác sĩ, ca làm việc, ngày nghỉ và khung giờ."));
                }
            }

            LoadDropdowns(lichHen);
            return View(lichHen);
        }

        private static bool lyDoKhamQuaDai(string? noiDung)
        {
            return noiDung != null && noiDung.Length > 500;
        }

        // =====================================================
        // SUA LICH - CHI SUA LY DO VA GHI CHU
        // KHONG CHO SUA TRANG THAI HOAC KHUNG GIO
        // =====================================================

        [Authorize(Roles = "QuanTriVien,NhanVienTiepNhan")]
        [HttpGet]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
                return NotFound();

            var lichHen = await _context.LichHens
                .Include(l => l.MaBacSiNavigation)
                    .ThenInclude(b => b.MaTaiKhoanNavigation)
                .Include(l => l.MaBenhNhanNavigation)
                    .ThenInclude(b => b.MaTaiKhoanNavigation)
                .Include(l => l.MaPhongKhamNavigation)
                .FirstOrDefaultAsync(l => l.MaLichHen == id);

            if (lichHen == null)
                return NotFound();

            if (lichHen.TrangThai == "DaHuy" ||
                lichHen.TrangThai == "DaKham")
            {
                TempData["ErrorMessage"] =
                    "Không thể chỉnh sửa lịch đã hủy hoặc đã khám.";

                return RedirectToAction(nameof(Index));
            }

            return View(lichHen);
        }

        [HttpPost]
        [Authorize(Roles = "QuanTriVien,NhanVienTiepNhan")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            [FromForm(Name = "MaLichHen")] int id,
            string? lyDoKham,
            string? ghiChu)
        {
            var lichHen = await _context.LichHens
                .FirstOrDefaultAsync(l => l.MaLichHen == id);

            if (lichHen == null)
                return NotFound();

            if (lichHen.TrangThai == "DaHuy" ||
                lichHen.TrangThai == "DaKham")
            {
                TempData["ErrorMessage"] =
                    "Không thể chỉnh sửa lịch đã hủy hoặc đã khám.";

                return RedirectToAction(nameof(Index));
            }

            if (lyDoKham != null && lyDoKham.Length > 500)
            {
                ModelState.AddModelError(
                    nameof(lyDoKham),
                    "Lý do khám không được vượt quá 500 ký tự.");
            }

            if (ghiChu != null && ghiChu.Length > 500)
            {
                ModelState.AddModelError(
                    nameof(ghiChu),
                    "Ghi chú không được vượt quá 500 ký tự.");
            }

            if (!ModelState.IsValid)
            {
                var lichHenView = await _context.LichHens
                    .Include(l => l.MaBacSiNavigation)
                        .ThenInclude(b => b.MaTaiKhoanNavigation)
                    .Include(l => l.MaBenhNhanNavigation)
                        .ThenInclude(b => b.MaTaiKhoanNavigation)
                    .Include(l => l.MaPhongKhamNavigation)
                    .FirstOrDefaultAsync(l => l.MaLichHen == id);

                if (lichHenView == null)
                    return NotFound();

                lichHenView.LyDoKham = lyDoKham;
                lichHenView.GhiChu = ghiChu;

                return View(lichHenView);
            }

            lichHen.LyDoKham = lyDoKham?.Trim();
            lichHen.GhiChu = ghiChu?.Trim();
            lichHen.NgayCapNhat = DateTime.Now;

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "Cập nhật thông tin lịch hẹn thành công.";

            return RedirectToAction(nameof(Index));
        }

        // =====================================================
        // DOI LICH - NHAN VIEN / QUAN TRI
        // Doi lich = dat lich moi + huy lich cu trong cung mot giao dich.
        // =====================================================

        private static bool CoTheDoiLich(LichHen lichHen)
        {
            return (lichHen.TrangThai == "ChoXacNhan" ||
                    lichHen.TrangThai == "DaXacNhan") &&
                   lichHen.ThoiGianBatDau > DateTime.Now;
        }

        [Authorize(Roles = "QuanTriVien,NhanVienTiepNhan")]
        [HttpGet]
        public async Task<IActionResult> DoiLich(int? id)
        {
            if (id == null)
                return NotFound();

            var lichHen = await _context.LichHens
                .AsNoTracking()
                .Include(l => l.MaBacSiNavigation)
                    .ThenInclude(b => b.MaTaiKhoanNavigation)
                .Include(l => l.MaBenhNhanNavigation)
                    .ThenInclude(b => b.MaTaiKhoanNavigation)
                .Include(l => l.MaPhongKhamNavigation)
                .FirstOrDefaultAsync(l => l.MaLichHen == id);

            if (lichHen == null)
                return NotFound();

            if (!CoTheDoiLich(lichHen))
            {
                TempData["ErrorMessage"] =
                    "Chỉ đổi được lịch đang chờ xác nhận hoặc đã xác nhận và chưa đến giờ khám.";

                return RedirectToAction(nameof(Index));
            }

            await LoadBacSiDatLich();
            return View(lichHen);
        }

        [HttpPost]
        [Authorize(Roles = "QuanTriVien,NhanVienTiepNhan")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DoiLich(
            int id,
            int maBacSi,
            DateTime thoiGianBatDau,
            string? lyDoKham,
            string? ghiChu)
        {
            var lichCu = await _context.LichHens
                .AsNoTracking()
                .FirstOrDefaultAsync(l => l.MaLichHen == id);

            if (lichCu == null)
                return NotFound();

            if (!CoTheDoiLich(lichCu))
            {
                TempData["ErrorMessage"] =
                    "Chỉ đổi được lịch đang chờ xác nhận hoặc đã xác nhận và chưa đến giờ khám.";

                return RedirectToAction(nameof(Index));
            }

            var bacSi = await _context.BacSis
                .AsNoTracking()
                .FirstOrDefaultAsync(b => b.MaBacSi == maBacSi && b.TrangThai);

            if (bacSi == null || bacSi.MaPhongKham <= 0)
            {
                TempData["ErrorMessage"] =
                    "Bác sĩ không tồn tại, đang ngừng hoạt động hoặc chưa có phòng khám.";

                return RedirectToAction(nameof(DoiLich), new { id });
            }

            if (thoiGianBatDau <= DateTime.Now)
            {
                TempData["ErrorMessage"] =
                    "Vui lòng chọn thời gian trong tương lai.";

                return RedirectToAction(nameof(DoiLich), new { id });
            }

            if (lyDoKham?.Length > 500 || ghiChu?.Length > 500)
            {
                TempData["ErrorMessage"] =
                    "Lý do khám và ghi chú không được vượt quá 500 ký tự.";

                return RedirectToAction(nameof(DoiLich), new { id });
            }

            int maTaiKhoan = GetMaTaiKhoan();

            // Lấy khung giờ trống TRƯỚC khi mở transaction
            // (lệnh đọc dùng kết nối riêng, không gắn transaction).
            List<KhungGio> khungGio;

            try
            {
                khungGio = await LayKhungGioTrong(maBacSi, thoiGianBatDau.Date);
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = LayThongBaoLoi(
                    ex,
                    "Không thể tải khung giờ trống.");

                return RedirectToAction(nameof(DoiLich), new { id });
            }

            var khung = khungGio.FirstOrDefault(k => k.BatDau == thoiGianBatDau);

            if (khung == null)
            {
                TempData["ErrorMessage"] =
                    "Khung giờ vừa chọn không còn trống hoặc không hợp lệ. Vui lòng chọn giờ khác.";

                return RedirectToAction(nameof(DoiLich), new { id });
            }

            string? lyDoMoi = string.IsNullOrWhiteSpace(lyDoKham)
                ? lichCu.LyDoKham
                : lyDoKham.Trim();

            string ghiChuMoi = string.IsNullOrWhiteSpace(ghiChu)
                ? $"Đổi từ lịch hẹn #{id}"
                : ghiChu.Trim();

            string ghiChuHuy =
                $"Đổi lịch sang {khung.BatDau:dd/MM/yyyy HH:mm}";

            await using var giaoDich =
                await _context.Database.BeginTransactionAsync();

            try
            {
                // 1. Đặt lịch mới (kiểm tra ca, ngày nghỉ, trùng lịch, khóa).
                FormattableString datMoi = $@"
                    EXEC dbo.sp_DatLichKham
                        @MaBenhNhan={lichCu.MaBenhNhan},
                        @MaBacSi={bacSi.MaBacSi},
                        @MaPhongKham={bacSi.MaPhongKham},
                        @ThoiGianBatDau={khung.BatDau},
                        @ThoiGianKetThuc={khung.KetThuc},
                        @LyDoKham={lyDoMoi},
                        @GhiChu={ghiChuMoi},
                        @MaTaiKhoan={maTaiKhoan}";

                await _context.Database.ExecuteSqlInterpolatedAsync(datMoi);

                // 2. Hủy lịch cũ (ghi lịch sử trạng thái).
                FormattableString huyCu =
                    $"EXEC dbo.sp_CapNhatTrangThaiLichHen @MaLichHen={id}, @TrangThaiMoi={"DaHuy"}, @MaTaiKhoan={maTaiKhoan}, @GhiChu={ghiChuHuy}";

                await _context.Database.ExecuteSqlInterpolatedAsync(huyCu);

                await giaoDich.CommitAsync();
            }
            catch (Exception ex)
            {
                try
                {
                    await giaoDich.RollbackAsync();
                }
                catch
                {
                    // Stored procedure có thể đã rollback toàn bộ giao dịch.
                }

                TempData["ErrorMessage"] = LayThongBaoLoi(
                    ex,
                    "Không thể đổi lịch. Khung giờ có thể vừa được người khác đặt hoặc lịch cũ không còn đổi được.");

                return RedirectToAction(nameof(DoiLich), new { id });
            }

            TempData["SuccessMessage"] =
                "Đổi lịch thành công. Lịch cũ đã hủy, lịch mới đang chờ xác nhận.";

            return RedirectToAction(nameof(Index));
        }

        // =====================================================
        // HUY LICH - NHAN VIEN / QUAN TRI
        // =====================================================

        [Authorize(Roles = "QuanTriVien,NhanVienTiepNhan")]
        [HttpGet]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
                return NotFound();

            var lichHen = await _context.LichHens
                .Include(l => l.MaBacSiNavigation)
                    .ThenInclude(b => b.MaTaiKhoanNavigation)
                .Include(l => l.MaBenhNhanNavigation)
                    .ThenInclude(b => b.MaTaiKhoanNavigation)
                .Include(l => l.MaPhongKhamNavigation)
                .FirstOrDefaultAsync(l => l.MaLichHen == id);

            if (lichHen == null)
                return NotFound();

            if (lichHen.TrangThai == "DaHuy" ||
                lichHen.TrangThai == "DaKham")
            {
                TempData["ErrorMessage"] =
                    "Lịch đã hủy hoặc đã khám không thể hủy thêm.";

                return RedirectToAction(nameof(Index));
            }

            return View(lichHen);
        }

        [HttpPost]
        [ActionName("Delete")]
        [Authorize(Roles = "QuanTriVien,NhanVienTiepNhan")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var lichHen = await _context.LichHens
                .AsNoTracking()
                .FirstOrDefaultAsync(l => l.MaLichHen == id);

            if (lichHen == null)
                return NotFound();

            if (lichHen.TrangThai != "ChoXacNhan" &&
                lichHen.TrangThai != "DaXacNhan")
            {
                TempData["ErrorMessage"] =
                    "Chỉ có thể hủy lịch đang chờ xác nhận hoặc đã xác nhận.";

                return RedirectToAction(nameof(Index));
            }

            try
            {
                int maTaiKhoan = GetMaTaiKhoan();

                string ghiChu =
                    "Nhân viên/quản trị viên hủy lịch hẹn";

                FormattableString sql =
                    $"EXEC dbo.sp_CapNhatTrangThaiLichHen @MaLichHen={id}, @TrangThaiMoi={"DaHuy"}, @MaTaiKhoan={maTaiKhoan}, @GhiChu={ghiChu}";

                await _context.Database.ExecuteSqlInterpolatedAsync(sql);

                TempData["SuccessMessage"] =
                    "Đã hủy lịch hẹn thành công.";
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = LayThongBaoLoi(
                    ex,
                    "Không thể hủy lịch hẹn. Vui lòng tải lại trang.");
            }

            return RedirectToAction(nameof(Index));
        }

        // =====================================================
        // BENH NHAN TU HUY LICH
        // =====================================================

        [HttpPost]
        [Authorize(Roles = "BenhNhan")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> HuyLichBenhNhan(int id)
        {
            int maTaiKhoan = GetMaTaiKhoan();

            var benhNhan = await _context.BenhNhans
                .FirstOrDefaultAsync(
                    b => b.MaTaiKhoan == maTaiKhoan);

            if (benhNhan == null)
                return Forbid();

            var lichHen = await _context.LichHens
                .AsNoTracking()
                .FirstOrDefaultAsync(l => l.MaLichHen == id);

            if (lichHen == null)
                return NotFound();

            if (lichHen.MaBenhNhan != benhNhan.MaBenhNhan)
                return Forbid();

            if (lichHen.TrangThai != "ChoXacNhan")
            {
                TempData["ErrorMessage"] =
                    "Chỉ có thể hủy lịch đang chờ xác nhận.";

                return RedirectToAction(nameof(Index));
            }

            if (lichHen.ThoiGianBatDau <= DateTime.Now)
            {
                TempData["ErrorMessage"] =
                    "Không thể hủy lịch đã đến giờ hoặc đã qua giờ khám.";

                return RedirectToAction(nameof(Index));
            }

            try
            {
                string ghiChu = "Bệnh nhân tự hủy lịch hẹn";

                FormattableString sql =
                    $"EXEC dbo.sp_CapNhatTrangThaiLichHen @MaLichHen={id}, @TrangThaiMoi={"DaHuy"}, @MaTaiKhoan={maTaiKhoan}, @GhiChu={ghiChu}";

                await _context.Database.ExecuteSqlInterpolatedAsync(sql);

                TempData["SuccessMessage"] =
                    "Đã hủy lịch hẹn thành công. Khung giờ có thể được đặt lại.";
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = LayThongBaoLoi(
                    ex,
                    "Không thể hủy lịch. Vui lòng tải lại trang.");
            }

            return RedirectToAction(nameof(Index));
        }

        // =====================================================
        // DROPDOWN
        // =====================================================

        private void LoadDropdowns(LichHen? lichHen = null)
        {
            var benhNhans = _context.BenhNhans
                .Include(b => b.MaTaiKhoanNavigation)
                .AsNoTracking()
                .AsEnumerable()
                .Select(b => new
                {
                    b.MaBenhNhan,
                    TenHienThi =
                        $"{b.MaTaiKhoanNavigation.HoTen} - " +
                        $"{b.MaTaiKhoanNavigation.SoDienThoai ?? "Chưa có SĐT"}"
                })
                .OrderBy(b => b.TenHienThi)
                .ToList();

            ViewData["MaBenhNhan"] = new SelectList(
                benhNhans,
                "MaBenhNhan",
                "TenHienThi",
                lichHen?.MaBenhNhan);

            var bacSis = _context.BacSis
                .Include(b => b.MaTaiKhoanNavigation)
                .AsNoTracking()
                .AsEnumerable()
                .Select(b => new
                {
                    b.MaBacSi,
                    TenHienThi =
                        $"BS. {b.MaTaiKhoanNavigation.HoTen} - " +
                        $"{b.HocVi ?? "Bác sĩ"} - " +
                        $"{b.MaTaiKhoanNavigation.SoDienThoai ?? "Chưa có SĐT"}"
                })
                .OrderBy(b => b.TenHienThi)
                .ToList();

            ViewData["MaBacSi"] = new SelectList(
                bacSis,
                "MaBacSi",
                "TenHienThi",
                lichHen?.MaBacSi);

            ViewData["MaPhongKham"] = new SelectList(
                _context.PhongKhams
                    .AsNoTracking()
                    .OrderBy(p => p.TenPhongKham),
                "MaPhongKham",
                "TenPhongKham",
                lichHen?.MaPhongKham);
        }
    }
}
