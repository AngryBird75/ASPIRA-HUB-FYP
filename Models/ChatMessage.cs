using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AspiraHub.Models
{
    [Table("ChatMessages")]
    public class ChatMessage
    {
        [Key]
        [Column("chat_id")]
        public int chat_id { get; set; }

        [Column("user_id")]
        public int user_id { get; set; }

        [MaxLength(20)]
        [Column("role")]
        public string role { get; set; } = "user"; // "user" or "bot"

        [Column("message")]
        public string message { get; set; } = "";

        [Column("sent_at")]
        public DateTime sent_at { get; set; } = DateTime.Now;

        [ForeignKey("user_id")]
        public User? User { get; set; }
    }
}
