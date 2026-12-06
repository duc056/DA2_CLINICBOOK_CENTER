using System.ComponentModel.DataAnnotations;

namespace ClinicBook.Models
{
    public class CapNhatTrangThaiRequest
    {
        [Required(ErrorMessage = "Vui lòng nhập trạng thái.")]
        [StringLength(30)]
        public string TrangThai { get; set; } = string.Empty;

        [StringLength(500, ErrorMessage = "Ghi chú không được vượt quá 500 ký tự.")]
        public string? GhiChu { get; set; }
    }
}
