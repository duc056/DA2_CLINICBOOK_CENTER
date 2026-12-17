
<div align="center">

# 🏥 CLINICBOOK

### HỆ THỐNG QUẢN LÝ PHÒNG KHÁM
### VÀ ĐẶT LỊCH KHÁM TRỰC TUYẾN

<img src="https://img.shields.io/badge/ASP.NET_Core-8.0-512BD4?style=for-the-badge&logo=dotnet&logoColor=white">
<img src="https://img.shields.io/badge/C%23-239120?style=for-the-badge&logo=csharp&logoColor=white">
<img src="https://img.shields.io/badge/SQL_Server-CC2927?style=for-the-badge&logo=microsoftsqlserver&logoColor=white">
<img src="https://img.shields.io/badge/Bootstrap-5-7952B3?style=for-the-badge&logo=bootstrap&logoColor=white">

**Healthcare Management & Online Appointment Booking System**

[🌐 GitHub Repository](https://github.com/duc056/DA2_CLINICBOOK_CENTER)

---

</div>

## 💙 01. GIỚI THIỆU

**ClinicBook** là hệ thống quản lý phòng khám và đặt lịch khám trực tuyến, được xây dựng bằng ASP.NET Core MVC.

Hệ thống hỗ trợ quản lý bệnh nhân, bác sĩ, chuyên khoa, phòng khám, ca làm việc và lịch hẹn. Đồng thời giúp bệnh nhân đăng ký lịch khám trực tuyến, nhân viên tiếp nhận xử lý lịch hẹn và bác sĩ quản lý kết quả khám bệnh.

⭐ **Điểm nổi bật:** Tự động sinh khung giờ khám còn trống dựa trên ca làm việc, ngày nghỉ và lịch hẹn đã đặt, giúp hạn chế xung đột lịch khám.

## ✨ 02. CHỨC NĂNG CHÍNH

| Chức năng | Mô tả |
|:---|:---|
| 👨‍💼 Quản lý tài khoản | Quản lý người dùng và phân quyền |
| 🧑‍⚕️ Quản lý bác sĩ | Quản lý thông tin và chuyên khoa |
| 🧑 Quản lý bệnh nhân | Quản lý hồ sơ bệnh nhân |
| 🏥 Quản lý phòng khám | Quản lý thông tin phòng khám |
| 📅 Quản lý ca làm việc | Thiết lập lịch làm việc bác sĩ |
| 🏖️ Quản lý ngày nghỉ | Theo dõi ngày nghỉ bác sĩ |
| 🕒 Đặt lịch trực tuyến | Đăng ký và theo dõi lịch khám |
| ⚡ Sinh khung giờ trống | Tự động xác định giờ khám khả dụng |
| 🔄 Đổi, hủy lịch hẹn | Đổi sang khung giờ hoặc bác sĩ khác, hủy lịch theo quyền |
| 📋 Kết quả khám | Quản lý thông tin kết quả khám |
| 📜 Lịch sử lịch hẹn | Theo dõi thay đổi trạng thái lịch hẹn |
| 📊 Báo cáo thống kê | Biểu đồ và bảng số liệu lịch hẹn theo khoảng ngày |

## 👥 03. VAI TRÒ HỆ THỐNG

| Vai trò | Quyền sử dụng |
|:---|:---|
| Administrator | Quản lý hệ thống và tài khoản |
| Receptionist | Quản lý dữ liệu và xử lý lịch hẹn |
| Doctor | Theo dõi lịch khám và kết quả khám |
| Patient | Đăng ký và theo dõi lịch khám |

## 🛠️ 04. CÔNG NGHỆ SỬ DỤNG

| Thành phần | Công nghệ |
|:---|:---|
| Backend | ASP.NET Core MVC |
| Ngôn ngữ | C# |
| Framework | .NET 8 |
| Frontend | HTML, CSS, JavaScript |
| UI Framework | Bootstrap 5 |
| JavaScript Library | jQuery |
| Biểu đồ | Chart.js |
| Database | Microsoft SQL Server |
| ORM | Entity Framework Core |
| Authentication | ASP.NET Core Authentication |
| Authorization | Role-based Authorization |

## 🔐 05. TÀI KHOẢN DEMO

| Vai trò | Tên đăng nhập |
|:---|:---|
| Administrator | admin |
| Receptionist | nhanvien |
| Doctor | bacsi |
| Patient | benhnhan |

> Mật khẩu được thiết lập trong quá trình khởi tạo dữ liệu demo của dự án.

## 🚀 06. CÀI ĐẶT VÀ CHẠY

**Yêu cầu:** .NET 8 SDK (hoặc Visual Studio 2022), SQL Server Express, SQL Server Management Studio, kết nối mạng để khôi phục gói NuGet và tải phông chữ, Chart.js.

**1. Tải mã nguồn**

```bash
git clone https://github.com/duc056/DA2_CLINICBOOK_CENTER.git
cd DA2_CLINICBOOK_CENTER
```

**2. Tạo cơ sở dữ liệu**

Mở `ClinicBook.sql` trong SSMS và chạy toàn bộ script. Script tạo database `ClinicBook`, 12 bảng, dữ liệu mẫu và 3 stored procedure.
Nếu báo lỗi đường dẫn, sửa vị trí tệp `.mdf`, `.ldf` ở đầu script cho đúng với máy đang dùng.

> Script được xuất từ SQL Server 2025 (MSSQL17). Trên phiên bản cũ hơn, cần hạ `COMPATIBILITY_LEVEL = 170` xuống mức máy hỗ trợ và bỏ các tùy chọn mà SSMS báo không nhận.

**3. Sửa chuỗi kết nối**

Trong `appsettings.json`, kiểm tra `ClinicBookConnection`. Mặc định là `Server=.\\SQLEXPRESS` với xác thực Windows.

**4. Chạy chương trình**

```bash
dotnet restore
dotnet run --launch-profile http
```

Mở <http://localhost:5056> và đăng nhập bằng tài khoản demo ở mục 05.

## 🎓 07. THÔNG TIN ĐỒ ÁN

<div align="center">

### TRƯỜNG ĐẠI HỌC NGUYỄN TRÃI
**KHOA CÔNG NGHỆ THÔNG TIN & CHUYỂN ĐỔI SỐ**

**BÁO CÁO THỰC TẬP CHUYÊN ĐỀ VÀ ĐỒ ÁN 2**

**ĐỀ TÀI: XÂY DỰNG HỆ THỐNG QUẢN LÝ PHÒNG KHÁM  
VÀ ĐẶT LỊCH KHÁM TRỰC TUYẾN (CLINICBOOK)**

</div>

| Thông tin | Nội dung |
|:---|:---|
| Giảng viên hướng dẫn | Th.S Trịnh Văn Chung |
| Lớp | K24CNT1 |
| Khóa | K24 |
| Năm thực hiện | 2026 |

### 👨‍👩‍👦‍👦 THÀNH VIÊN NHÓM

| MSSV | Họ và tên | Vai trò |
|:---|:---|:---|
| 2410900028 | **Tống Sỹ Đức** | 👑 **Trưởng nhóm (Leader)** |
| 2410900044 | Phạm Đăng Khoa | Thành viên |
| 2410900042 | Trần Quốc Khánh | Thành viên |
| 2410900032 | Nguyễn Ngọc Hiếu | Thành viên |

---

<div align="center">

### 💙 CLINICBOOK

**SMART HEALTHCARE – BETTER EXPERIENCE**

*Making Healthcare Management Simpler and Smarter.*

**© 2026 ClinicBook | K24CNT1 – NTU**

⭐ Thank you for visiting our project! ⭐

</div>
