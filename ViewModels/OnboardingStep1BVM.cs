using System.ComponentModel.DataAnnotations;

namespace AspiraHub.ViewModels
{
    public class OnboardingStep1BVM
    {
        [Required(ErrorMessage = "Please select your degree program")]
        public int DegreeProgramId { get; set; }

        [Required(ErrorMessage = "Please select your current semester")]
        [Range(1, 20, ErrorMessage = "Please select a valid semester")]
        public int CurrentSemester { get; set; }

        public List<DegreeProgramOption> AvailablePrograms { get; set; } = new();
    }

    public class DegreeProgramOption
    {
        public int ProgramId { get; set; }
        public string ProgramName { get; set; } = "";
        public string FullName { get; set; } = "";
        public int TotalSemesters { get; set; }
    }
}