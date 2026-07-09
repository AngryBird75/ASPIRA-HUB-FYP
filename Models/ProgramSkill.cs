using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AspiraHub.Models
{
    // Explicit program → skill mapping for Undergraduate/Graduate degree
    // programs (BSCS, BBA, etc.), where DegreePrograms.category is too
    // coarse to filter meaningfully (that category field only really
    // distinguishes Intermediate streams: ICS / Pre-Engineering / Commerce).
    // Checked first in SkillCatalogService; falls back to category
    // matching, then to the full catalog, so nothing breaks for programs
    // that don't have rows here yet.
    [Table("ProgramSkills")]
    public class ProgramSkill
    {
        [Key]
        [Column("program_skill_id")]
        public int program_skill_id { get; set; }

        [Column("program_id")]
        public int program_id { get; set; }

        [Column("skill_id")]
        public int skill_id { get; set; }

        [ForeignKey(nameof(program_id))]
        public DegreeProgram? Program { get; set; }

        [ForeignKey(nameof(skill_id))]
        public Skill? Skill { get; set; }
    }
}
