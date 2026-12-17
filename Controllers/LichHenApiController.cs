using System.Security.Claims;
using ClinicBook.Data;
using ClinicBook.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace ClinicBook.Controllers.Api;

[ApiController]
[Route("api/lich-hen")]
[Authorize(Roles = "QuanTriVien,NhanVienTiepNhan")]
public class LichHenApiController : ControllerBase
{
    private readonly ClinicBookContext _context;
    private readonly ILogger<LichHenApiController> _logger;

    public LichHenApiController(
        ClinicBookContext context,
        ILogger<LichHenApiController> logger)
    {
        _context = context;
        _logger = logger;
    }

    // GET: api/lich-hen
    [HttpGet]
    public async Task<IActionResult> GetDanhSach(
        DateTime? from,
        DateTime? to,
        string? trangThai,
        int? maBacSi,
        string? tuKhoa,
        int page = 1,
        int pageSize = 20)
    {
        if (page < 1)
            return BadRequest(new { message = "Trang phải lớn hơn hoặc bằng 1." });

        if (pageSize < 1 || pageSize > 100)
            return BadRequest(new { message = "pageSize phải từ 1 đến 100." });

        if (from.HasValue && to.HasValue && from.Value.Date > to.Value.Date)
            return BadRequest(new { message = "Ngày bắt đầu không được sau ngày kết thúc." });

        var query = _context.LichHens
            .AsNoTracking()
            .AsQueryable();

        if (from.HasValue)
            query = query.Where(l => l.ThoiGianBatDau >= from.Value.Date);

        if (to.HasValue)
            query = query.Where(l => l.ThoiGianBatDau < to.Value.Date.AddDays(1));

        if (!string.IsNullOrWhiteSpace(trangThai))
            query = query.Where(l => l.TrangThai == trangThai.Trim());

        if (maBacSi.HasValue)
            query = query.Where(l => l.MaBacSi == maBacSi.Value);

        if (!string.IsNullOrWhiteSpace(tuKhoa))
        {
            var keyword = tuKhoa.Trim();

            query = query.Where(l =>
                l.MaBenhNhanNavigation.MaTaiKhoanNavigation.HoTen.Contains(keyword) ||
                l.MaBacSiNavigation.MaTaiKhoanNavigation.HoTen.Contains(keyword) ||
                (l.LyDoKham != null && l.LyDoKham.Contains(keyword)));
        }

        var total = await query.CountAsync();

        var items = await query
            .OrderByDescending(l => l.ThoiGianBatDau)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(l => new
            {
                l.MaLichHen,
                l.MaBenhNhan,
                TenBenhNhan = l.MaBenhNhanNavigation.MaTaiKhoanNavigation.HoTen,
                SoDienThoaiBenhNhan = l.MaBenhNhanNavigation.MaTaiKhoanNavigation.SoDienThoai,
                l.MaBacSi,
                TenBacSi = l.MaBacSiNavigation.MaTaiKhoanNavigation.HoTen,
                l.MaPhongKham,
                TenPhongKham = l.MaPhongKhamNavigation.TenPhongKham,
                l.ThoiGianBatDau,
                l.ThoiGianKetThuc,
                l.LyDoKham,
                l.TrangThai,
                l.GhiChu,
                l.NgayDat,
                l.NgayCapNhat
            })
            .ToListAsync();

        return Ok(new
        {
            page,
            pageSize,
            total,
            totalPages = (int)Math.Ceiling(total / (double)pageSize),
            items
        });
    }

    // GET: api/lich-hen/5
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetChiTiet(int id)
    {
        var item = await _context.LichHens
            .AsNoTracking()
            .Where(l => l.MaLichHen == id)
            .Select(l => new
            {
                l.MaLichHen,
                l.MaBenhNhan,
                TenBenhNhan = l.MaBenhNhanNavigation.MaTaiKhoanNavigation.HoTen,
                EmailBenhNhan = l.MaBenhNhanNavigation.MaTaiKhoanNavigation.Email,
                SoDienThoaiBenhNhan = l.MaBenhNhanNavigation.MaTaiKhoanNavigation.SoDienThoai,
                l.MaBacSi,
                TenBacSi = l.MaBacSiNavigation.MaTaiKhoanNavigation.HoTen,
                HocViBacSi = l.MaBacSiNavigation.HocVi,
                l.MaPhongKham,
                TenPhongKham = l.MaPhongKhamNavigation.TenPhongKham,
                l.ThoiGianBatDau,
                l.ThoiGianKetThuc,
                l.LyDoKham,
                l.TrangThai,
                l.GhiChu,
                l.NgayDat,
                l.NgayCapNhat
            })
            .FirstOrDefaultAsync();

        if (item == null)
            return NotFound(new { message = "Không tìm thấy lịch hẹn." });

        return Ok(item);
    }

    // PUT: api/lich-hen/5/trang-thai
    [HttpPut("{id:int}/trang-thai")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CapNhatTrangThai(
        int id,
        [FromBody] CapNhatTrangThaiRequest request)
    {
        var lichHen = await _context.LichHens
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.MaLichHen == id);

        if (lichHen == null)
            return NotFound(new { message = "Không tìm thấy lịch hẹn." });

        var trangThaiMoi = request.TrangThai.Trim();
        var trangThaiCu = lichHen.TrangThai;

        if (string.Equals(
            trangThaiCu,
            trangThaiMoi,
            StringComparison.OrdinalIgnoreCase))
        {
            return Ok(new
            {
                message = "Lịch hẹn đã ở trạng thái này.",
                maLichHen = id,
                trangThai = trangThaiCu
            });
        }

        var maTaiKhoanText = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!int.TryParse(maTaiKhoanText, out int maTaiKhoan))
            return Unauthorized(new { message = "Không xác định được tài khoản." });

        // Các bước chuyển được phép, giống trang danh sách lịch hẹn.
        // DaKham chỉ được đặt khi bác sĩ lưu kết quả khám.
        bool chuyenHopLe =
            (trangThaiCu == "ChoXacNhan" &&
                (trangThaiMoi == "DaXacNhan" || trangThaiMoi == "DaHuy")) ||
            (trangThaiCu == "DaXacNhan" && trangThaiMoi == "DaHuy");

        if (!chuyenHopLe)
        {
            return BadRequest(new
            {
                message = $"Không thể chuyển lịch hẹn từ {trangThaiCu} sang {trangThaiMoi}."
            });
        }

        string ghiChu = string.IsNullOrWhiteSpace(request.GhiChu)
            ? "Cập nhật trạng thái qua API"
            : request.GhiChu.Trim();

        try
        {
            // Stored procedure khóa dòng, kiểm tra quyền, cập nhật và ghi lịch sử.
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"EXEC dbo.sp_CapNhatTrangThaiLichHen @MaLichHen={id}, @TrangThaiMoi={trangThaiMoi}, @MaTaiKhoan={maTaiKhoan}, @GhiChu={ghiChu}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi cập nhật trạng thái lịch hẹn {MaLichHen} qua API.", id);

            // Chỉ trả thông báo nghiệp vụ do stored procedure THROW (mã >= 50000).
            if (ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException loiSql &&
                loiSql.Number >= 50000)
            {
                return BadRequest(new { message = loiSql.Message });
            }

            return StatusCode(500, new { message = "Không thể cập nhật trạng thái lịch hẹn." });
        }

        return Ok(new
        {
            message = "Cập nhật trạng thái thành công.",
            maLichHen = id,
            trangThaiCu,
            trangThaiMoi
        });
    }
}
