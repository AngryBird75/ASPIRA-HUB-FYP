using System.ComponentModel.DataAnnotations;

namespace AspiraHub.ViewModels
{
    public class OnboardingStep2VM
    {
        // No free text — must be a real Universities.university_id, checked
        // server-side against the DB so a tampered form post can't sneak in
        // a bogus id.
        [Required(ErrorMessage = "Please select your university.")]
        [Range(1, int.MaxValue, ErrorMessage = "Please select your university.")]
        public int UniversityId { get; set; }

        [Required(ErrorMessage = "Please enter your major / subject.")]
        [MaxLength(100)]
        [RegularExpression(@"^[A-Za-z][A-Za-z\s&\-/]{1,99}$",
            ErrorMessage = "Please enter a valid subject/major name (letters only).")]
        public string Major { get; set; } = "";

        // Populated by the controller for the dropdown — not bound from the form.
        public List<UniversityOption> AvailableUniversities { get; set; } = new();

        // Populated by the controller from Step1 (not bound from the form) — lets
        // the view say "College" for Intermediate students and "University" for
        // Undergraduate/Graduate, instead of always saying "University".
        public string EducationLevel { get; set; } = "";
    }

    public class UniversityOption
    {
        public int UniversityId { get; set; }
        public string Name { get; set; } = "";
    }
}
