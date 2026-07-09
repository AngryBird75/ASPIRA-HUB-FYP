using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AspiraHub.Models
{
    [Table("Universities")]
    public class University
    {
        [Key]
        [Column("university_id")]
        public int university_id { get; set; }

        [Required, MaxLength(200)]
        [Column("name")]
        public string name { get; set; } = "";

        [MaxLength(200)]
        [Column("location")]
        public string? location { get; set; }

        [Column("ranking")]
        public int? ranking { get; set; }

        [MaxLength(50)]
        [Column("type")]
        public string? type { get; set; }

        [MaxLength(50)]
        [Column("environment")]
        public string? environment { get; set; }

        [Column("avg_fee_per_semester")]
        public int? avg_fee_per_semester { get; set; }

        [Column("latitude")]
        public double? latitude { get; set; }

        [Column("longitude")]
        public double? longitude { get; set; }

        [Column("programs")]
        public string? programs { get; set; }

        [MaxLength(200)]
        [Column("website")]
        public string? website { get; set; }

        [Column("description")]
        public string? description { get; set; }

        [Column("facilities")]
        public string? facilities { get; set; }

        [Column("fee_structure")]
        public string? fee_structure { get; set; }

        [Column("admission_open_date")]
        public DateTime? admission_open_date { get; set; }

        [MaxLength(20)]
        [Column("contact_phone")]
        public string? contact_phone { get; set; }

        [MaxLength(100)]
        [Column("contact_email")]
        public string? contact_email { get; set; }
    }
}