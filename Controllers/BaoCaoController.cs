using ClinicBook.Data;
using ClinicBook.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClinicBook.Controllers;

[Authorize(Roles = "QuanTriVien,NhanVienTiepNhan")]
public class BaoCaoController : Controller
{
    private readonly ClinicBookContext _context;

    public BaoCaoController(ClinicBookContext context)
    {
        _context = context;
    }

    public IActionResult Index(DateTime? tuNgay, DateTime? denNgay)
    {
        var homNay = DateTime.Today;

        ViewBag.TuNgay = (tuNgay ?? new DateTime(homNay.Year, homNay.Month, 1))
            .ToString("yyyy-MM-dd");

        ViewBag.DenNgay = (denNgay ?? homNay)
            .ToString("yyyy-MM-dd");

        return View();
    }

    [HttpGet]
    public async Task<IActionResult> ThongKe(DateTime? tuNgay, DateTime? denNgay)
    {
        var homNay = DateTime.Today;

        var ngayBatDau = (tuNgay ??
            new DateTime(homNay.Year, homNay.Month, 1)).Date;

        var ngayKetThuc = (denNgay ?? homNay).Date;

        if (ngayBatDau > ngayKetThuc)
        {
            return BadRequest(new
            {
                thanhCong = false,
                thongBao = "Ngày bắt đầu không được lớn hơn ngày kết thúc."
            });
        }

        var ngayKetThucDocQuyen = ngayKetThuc.AddDays(1);

        var query = _context.LichHens
            .AsNoTracking()
            .Where(x =>
                x.ThoiGianBatDau >= ngayBatDau &&
                x.ThoiGianBatDau < ngayKetThucDocQuyen);

        // Tổng số lịch hẹn
        var tongLichHen = await query.CountAsync();

        // Thống kê theo trạng thái
        var theoTrangThai = await query
            .GroupBy(x => x.TrangThai)
            .Select(g => new
            {
                TrangThai = g.Key,
                SoLuong = g.Count()
            })
            .OrderByDescending(x => x.SoLuong)
            .ToListAsync();

        // Các số liệu tổng hợp theo trạng thái
        var choXacNhan = await query.CountAsync(x => x.TrangThai == "ChoXacNhan");
        var daXacNhan = await query.CountAsync(x => x.TrangThai == "DaXacNhan");
        var daKham = await query.CountAsync(x => x.TrangThai == "DaKham");
        var daHuy = await query.CountAsync(x => x.TrangThai == "DaHuy");

        // Thống kê theo ngày
        var theoNgayRaw = await query
            .GroupBy(x => x.ThoiGianBatDau.Date)
            .Select(g => new
            {
                Ngay = g.Key,
                SoLuong = g.Count()
            })
            .OrderBy(x => x.Ngay)
            .ToListAsync();

        var theoNgay = theoNgayRaw.Select(x => new
        {
            Ngay = x.Ngay.ToString("dd/MM/yyyy"),
            SoLuong = x.SoLuong
        }).ToList();

        // Thống kê theo tháng
        var theoThangRaw = await query
            .GroupBy(x => new
            {
                x.ThoiGianBatDau.Year,
                Thang = x.ThoiGianBatDau.Month
            })
            .Select(g => new
            {
                g.Key.Year,
                g.Key.Thang,
                SoLuong = g.Count()
            })
            .OrderBy(x => x.Year)
            .ThenBy(x => x.Thang)
            .ToListAsync();

        var theoThang = theoThangRaw.Select(x => new
        {
            Thang = $"Tháng {x.Thang}/{x.Year}",
            SoLuong = x.SoLuong
        }).ToList();

        // Thống kê theo bác sĩ
        var theoBacSi = await query
            .GroupBy(x => new
            {
                x.MaBacSi,
                HoTen = x.MaBacSiNavigation.MaTaiKhoanNavigation.HoTen
            })
            .Select(g => new
            {
                g.Key.MaBacSi,
                TenBacSi = g.Key.HoTen,
                SoLuong = g.Count()
            })
            .OrderByDescending(x => x.SoLuong)
            .ToListAsync();

        // Thống kê theo chuyên khoa chính của bác sĩ.
        // Mỗi lịch hẹn chỉ được tính vào một chuyên khoa chính.
        var theoChuyenKhoa = await query
            .Select(x => new
            {
                TenChuyenKhoa = x.MaBacSiNavigation.BacSiChuyenKhoas
                    .Where(y => y.LaChuyenKhoaChinh)
                    .Select(y => y.MaChuyenKhoaNavigation.TenChuyenKhoa)
                    .FirstOrDefault() ?? "Chưa phân công chuyên khoa"
            })
            .GroupBy(x => x.TenChuyenKhoa)
            .Select(g => new
            {
                TenChuyenKhoa = g.Key,
                SoLuong = g.Count()
            })
            .OrderByDescending(x => x.SoLuong)
            .ToListAsync();

        return Json(new
        {
            thanhCong = true,
            tuNgay = ngayBatDau.ToString("yyyy-MM-dd"),
            denNgay = ngayKetThuc.ToString("yyyy-MM-dd"),

            tongLichHen,
            choXacNhan,
            daXacNhan,
            daKham,
            daHuy,

            theoNgay,
            theoThang,
            theoTrangThai,
            theoBacSi,
            theoChuyenKhoa
        });
    }
}