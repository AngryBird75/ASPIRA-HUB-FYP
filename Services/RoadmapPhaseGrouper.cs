namespace AspiraHub.Services
{
    public static class RoadmapPhaseGrouper
    {
        public static class PhaseStatus
        {
            public const string Locked = "Locked";
            public const string Active = "Active";
            public const string Completed = "Completed";
        }

        public static class PhaseName
        {
            public const string GettingStarted = "Getting Started";
            public const string AcademicPath = "Academic Path";     // legacy fallback — old roadmaps created before per-semester phases
            public const string SkillAssessment = "Skill Assessment";
            public const string SkillBuilding = "Skill Building";   // legacy fallback — old roadmaps / Career-only roadmaps
            public const string PortfolioPractice = "Portfolio & Practice";
            public const string JobReadiness = "Job Readiness";
        }

        // Tracks — phases in different tracks unlock independently.
        public static class Track
        {
            public const string Academic = "Academic";
            public const string Career = "Career";
            public const string Neutral = "Neutral";
        }

        private static readonly Dictionary<string, string> FixedTracks = new()
        {
            [PhaseName.GettingStarted] = Track.Neutral,
            [PhaseName.AcademicPath] = Track.Academic,
            [PhaseName.SkillAssessment] = Track.Career,
            [PhaseName.SkillBuilding] = Track.Career,
            [PhaseName.PortfolioPractice] = Track.Career,
            [PhaseName.JobReadiness] = Track.Career
        };

        public static bool IsSemesterPhase(string phaseName)
            => phaseName.StartsWith("Semester ") || phaseName.StartsWith("Year ");

        public static string GetTrack(string phaseName)
        {
            if (IsSemesterPhase(phaseName)) return Track.Academic;
            return FixedTracks.GetValueOrDefault(phaseName, Track.Neutral);
        }

        // Phases used to come from a fixed static list (PhaseOrder). Now that each
        // semester/year becomes its own dynamically-named phase ("Semester 3", "Semester 4"...),
        // there's no fixed list to iterate — instead every phase gets an order key,
        // and callers sort by that key. Getting Started and Skill Assessment always
        // come first; Semester/Year phases sort by their own number; Portfolio &
        // Practice / Job Readiness always come last.
        public static int GetOrderKey(string phaseName)
        {
            if (phaseName == PhaseName.GettingStarted) return 0;
            if (phaseName == PhaseName.SkillAssessment) return 1;
            if (TryGetSemesterNumber(phaseName, out int n)) return 10 + n;
            if (phaseName == PhaseName.AcademicPath) return 5;
            if (phaseName == PhaseName.SkillBuilding) return 50;
            if (phaseName == PhaseName.PortfolioPractice) return 90;
            if (phaseName == PhaseName.JobReadiness) return 95;
            return 200;
        }

        public static bool TryGetSemesterNumber(string phaseName, out int number)
        {
            number = 0;
            if (!IsSemesterPhase(phaseName)) return false;
            var parts = phaseName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return parts.Length >= 2 && int.TryParse(parts[1], out number);
        }

        private static readonly Dictionary<string, string> Descriptions = new()
        {
            [PhaseName.GettingStarted] = "An overview of your roadmap and your first step.",
            [PhaseName.AcademicPath] = "Complete your degree/program's academic milestones stage by stage.",
            [PhaseName.SkillAssessment] = "See which skills you already have and which ones are missing.",
            [PhaseName.SkillBuilding] = "Learn the missing skills required for this career.",
            [PhaseName.PortfolioPractice] = "Apply what you've learned to real project(s).",
            [PhaseName.JobReadiness] = "Start applying for internships and jobs."
        };

        private static readonly Dictionary<string, string> Icons = new()
        {
            [PhaseName.GettingStarted] = "",
            [PhaseName.AcademicPath] = "",
            [PhaseName.SkillAssessment] = "",
            [PhaseName.SkillBuilding] = "",
            [PhaseName.PortfolioPractice] = "",
            [PhaseName.JobReadiness] = ""
        };

        public static string GetPhaseName(string stepTitle)
            => TryGetPhaseName(stepTitle, out var phase, out _) ? phase : PhaseName.GettingStarted;

        public static bool TryGetPhaseName(string stepTitle, out string phaseName, out bool matched)
        {
            if (string.IsNullOrWhiteSpace(stepTitle))
            {
                phaseName = PhaseName.GettingStarted;
                matched = false;
                return true;
            }

            if (stepTitle == PhaseName.GettingStarted || stepTitle == "A Quick Heads-Up"
                || stepTitle.StartsWith("Explore "))
            {
                phaseName = PhaseName.GettingStarted;
                matched = true;
                return true;
            }

            // "Semester 3: Data Structures" / "Semester 3: Learn JavaScript" / "Year 2: ..."
            // — everything before the colon becomes the phase name, so an academic
            // milestone AND the career skills paced alongside it in that same
            // semester land in the same phase card, instead of two disconnected lists.
            if (stepTitle.StartsWith("Semester ") || stepTitle.StartsWith("Year "))
            {
                phaseName = stepTitle.Split(':')[0].Trim();
                matched = true;
                return true;
            }

            if (stepTitle == "Complete Your Academic Requirements")
            {
                phaseName = PhaseName.AcademicPath;
                matched = true;
                return true;
            }

            if (stepTitle is "Add Your Skills to Your Profile" or "Skills You Already Bring"
                || stepTitle.StartsWith("Research"))
            {
                phaseName = PhaseName.SkillAssessment;
                matched = true;
                return true;
            }

            if (stepTitle.StartsWith("Learn "))
            {
                phaseName = PhaseName.SkillBuilding;
                matched = true;
                return true;
            }

            if (stepTitle is "Build a Portfolio Project" or "You're Skill-Ready")
            {
                phaseName = PhaseName.PortfolioPractice;
                matched = true;
                return true;
            }

            if (stepTitle is "Find an Internship" or "Start Applying for Jobs")
            {
                phaseName = PhaseName.JobReadiness;
                matched = true;
                return true;
            }

            phaseName = PhaseName.GettingStarted;
            matched = false;
            return true;
        }

        public static string GetDescription(string phase)
        {
            if (Descriptions.TryGetValue(phase, out var d)) return d;
            if (IsSemesterPhase(phase)) return "Your academic milestone for this semester, plus the career skills paced alongside it.";
            return "";
        }

        public static string GetIcon(string phase)
        {
            if (Icons.TryGetValue(phase, out var ic)) return ic;
            return "";
        }
    }
}
