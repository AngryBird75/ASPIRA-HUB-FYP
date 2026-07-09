using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AspiraHub.Models
{
    [Table("UniversitySuggestions")]
    public class UniversitySuggestion
    {
        [Key]
        [Column("suggestion_id")]
        public int suggestion_id { get; set; }

        [Column("student_id")]
        public int student_id { get; set; }

        [Required, MaxLength(200)]
        [Column("university_name")]
        public string university_name { get; set; } = "";

        [MaxLength(100)]
        [Column("city")]
        public string? city { get; set; }

        [MaxLength(500)]
        [Column("note")]
        public string? note { get; set; }

        [Column("submitted_at")]
        public DateTime submitted_at { get; set; } = DateTime.Now;

        [MaxLength(20)]
        [Column("status")]
        public string status { get; set; } = "Pending";
    }
}