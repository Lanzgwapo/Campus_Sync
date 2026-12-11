using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Spectre.Console; // NEW: library for tables and panels in the console

namespace CampusSync
{
    // this class keeps the info of every user (admin, teacher, student)
    public class User
    {
        public string UserId { get; set; }
        public string Username { get; set; }
        public string Password { get; set; }
        public string FullName { get; set; }
        public string Role { get; set; }
        public string ProgramCode { get; set; }
        public string SectionCode { get; set; }

        public User(string userId, string username, string password,
            string fullName, string role, string programCode = "",
            string sectionCode = "")
        {
            UserId = userId;
            Username = username;
            Password = password;
            FullName = fullName;
            Role = role;
            ProgramCode = programCode;
            SectionCode = sectionCode;
        }

        // checks if the username and password are correct
        public bool CheckLogin(string username, string password)
        {
            return Username == username && Password == password;
        }
    }

    // Stores the code and name of an academic program.
    public class AcademicProgram
    {
        public string Code { get; set; }
        public string Name { get; set; }

        public AcademicProgram(string code, string name)
        {
            Code = code;
            Name = name;
        }
    }

    // this class keeps the details of a subject
    // (lecture and lab hours per week, and lecture and lab units)
    public class Subject
    {
        public string SubjectCode { get; set; }
        public string SubjectName { get; set; }
        public int LecHours { get; set; }
        public int LabHours { get; set; }
        public int LecUnits { get; set; }
        public int LabUnits { get; set; }
        public string ProgramCode { get; set; }
        public int YearLevel { get; set; }   // year the subject is taken
        public int Semester { get; set; }    // 1 or 2 (the semester the subject is taken)

        // the total units is the lecture units + the lab units
        public int Units
        {
            get { return LecUnits + LabUnits; }
        }

        public Subject(string subjectCode, string subjectName,
            int lecHours, int labHours, int lecUnits, int labUnits,
            string programCode, int yearLevel, int semester)
        {
            SubjectCode = subjectCode;
            SubjectName = subjectName;
            LecHours = lecHours;
            LabHours = labHours;
            LecUnits = lecUnits;
            LabUnits = labUnits;
            ProgramCode = programCode;
            YearLevel = yearLevel;
            Semester = semester;
        }
    }

    // this class keeps the info of a section (like H1 or K2)
    // a section is for one year level, and only the subjects of that
    // same year level can be scheduled for it
    public class Section
    {
        public string SectionCode { get; set; }
        public string ProgramCode { get; set; }
        public int YearLevel { get; set; }

        public Section(string sectionCode, string programCode, int yearLevel)
        {
            SectionCode = sectionCode;
            ProgramCode = programCode;
            YearLevel = yearLevel;
        }
    }

    // this class keeps a class schedule (subject, section, teacher, room, day, time)
    public class Schedule
    {
        public string ScheduleId { get; set; }
        public string SubjectCode { get; set; }
        public string SectionCode { get; set; }
        public string TeacherUsername { get; set; }
        public string Room { get; set; }
        public string Day { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public string Type { get; set; } // "Lec" or "Lab"

        public Schedule(string scheduleId, string subjectCode,
            string sectionCode, string teacherUsername, string room,
            string day, TimeSpan startTime, TimeSpan endTime, string type)
        {
            ScheduleId = scheduleId;
            SubjectCode = subjectCode;
            SectionCode = sectionCode;
            TeacherUsername = teacherUsername;
            Room = room;
            Day = day;
            StartTime = startTime;
            EndTime = endTime;
            Type = type;
        }

        // checks if two classes are on the same day and the times overlap
        public bool Overlaps(Schedule other)
        {
            return Day.Equals(other.Day, StringComparison.OrdinalIgnoreCase)
                && StartTime < other.EndTime
                && other.StartTime < EndTime;
        }
    }

    // this class keeps one subject inside a student's load
    public class StudentLoad
    {
        public string StudentUsername { get; set; }
        public string SubjectCode { get; set; }
        public int Units { get; set; }
        public string ScheduleId { get; set; }

        public StudentLoad(string studentUsername, string subjectCode,
            int units, string scheduleId)
        {
            StudentUsername = studentUsername;
            SubjectCode = subjectCode;
            Units = units;
            ScheduleId = scheduleId;
        }
    }

    public class CampusSyncManager
    {
        public List<User> Users = new List<User>();
        public List<AcademicProgram> Programs =
            new List<AcademicProgram>();
        public List<Subject> Subjects = new List<Subject>();
        public List<Section> Sections = new List<Section>();
        public List<Schedule> Schedules = new List<Schedule>();
        public List<StudentLoad> StudentLoads =
            new List<StudentLoad>();

        // Stores whether each upper-year student uses Block or Non-Block Mode.
        private Dictionary<string, string> StudentEnrollmentModes =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private readonly string dataFolder =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                "CampusSyncData");

        private int skippedLines = 0;

        public CampusSyncManager()
        {
            Directory.CreateDirectory(dataFolder);
            LoadAllData();
            AddDefaultData();
            AddInitialAcademicRecords();

            if (skippedLines > 0)
            {
                ShowError(skippedLines +
                    " saved record(s) could not be loaded.");
            }
        }

        // prints a green message when something worked
        public static void ShowSuccess(string message)
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine(message);
            Console.ResetColor();
        }

        // prints a red message when there is an error or conflict
        public static void ShowError(string message)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine(message);
            Console.ResetColor();
        }

        // ===== TABLE HELPERS (NEW) =====
        // every table in the program is made with these two methods,
        // so all the tables look the same

        // makes an empty table with a title and column names
        public static Table MakeTable(string title, params string[] columns)
        {
            Table table = new Table();
            table.Title = new TableTitle("[bold yellow]" + Markup.Escape(title) + "[/]");
            table.Border = TableBorder.Rounded;
            table.BorderColor(Spectre.Console.Color.Blue);

            foreach (string column in columns)
            {
                table.AddColumn(new TableColumn("[bold]" + Markup.Escape(column) + "[/]"));
            }

            return table;
        }

        // adds one row to a table
        // Markup.Escape is used so that typed text like "[abc]" doesn't break the table
        public static void AddRow(Table table, params string[] cells)
        {
            table.AddRow(cells.Select(c => Markup.Escape(c ?? "")).ToArray());
        }

        // gets the location of a text file
        private string FilePath(string fileName)
        {
            return Path.Combine(dataFolder, fileName);
        }

        // the text files are plain text so they can be edited by hand
        // the "|" sign separates the parts of a line, so it can't be used
        // inside a value (it is changed to "/" when saving)
        private string Encode(string value)
        {
            return (value ?? "").Replace("|", "/");
        }

        // gives back the text from the file (extra spaces are removed)
        private string Decode(string value)
        {
            return value.Trim();
        }

        // ===== TIME HELPERS =====
        // times are shown and saved in 12-hour format, like 9:00 AM or 1:30 PM

        private static readonly string[] TimeFormats = { "h:mm tt", "h:mmtt" };

        // changes a time to 12-hour text (example: 13:30 becomes 1:30 PM)
        public static string FormatTime(TimeSpan time)
        {
            return new DateTime(2000, 1, 1).Add(time)
                .ToString("h:mm tt", CultureInfo.InvariantCulture);
        }

        public static bool TryParseTime(string text, out TimeSpan time)
        {
            time = TimeSpan.Zero;

            if (DateTime.TryParseExact((text ?? "").Trim(), TimeFormats,
                CultureInfo.InvariantCulture, DateTimeStyles.None,
                out DateTime result))
            {
                time = result.TimeOfDay;
                return true;
            }

            return false;
        }
        private void SaveUsers()
        {
            List<string> lines = new List<string>();

            foreach (User user in Users)
            {
                lines.Add(string.Join("|",
                    Encode(user.UserId),
                    Encode(user.Username),
                    Encode(user.Password),
                    Encode(user.FullName),
                    Encode(user.Role),
                    Encode(user.ProgramCode),
                    Encode(user.SectionCode)));
            }

            File.WriteAllLines(FilePath("accounts.txt"), lines);
        }

        // saves the programs in programs.txt
        private void SavePrograms()
        {
            List<string> lines = new List<string>();

            foreach (AcademicProgram program in Programs)
            {
                lines.Add(string.Join("|",
                    Encode(program.Code),
                    Encode(program.Name)));
            }

            File.WriteAllLines(FilePath("programs.txt"), lines);
        }

        // saves the subjects and their units
        private void SaveSubjects()
        {
            List<string> lines = new List<string>();

            foreach (Subject subject in Subjects)
            {
                lines.Add(string.Join("|",
                    Encode(subject.SubjectCode),
                    Encode(subject.SubjectName),
                    subject.LecHours.ToString(),
                    subject.LabHours.ToString(),
                    subject.LecUnits.ToString(),
                    subject.LabUnits.ToString(),
                    Encode(subject.ProgramCode),
                    subject.YearLevel.ToString(),
                    subject.Semester.ToString()));
            }

            File.WriteAllLines(FilePath("subjects.txt"), lines);
        }

        // saves the sections that the admin made
        private void SaveSections()
        {
            List<string> lines = new List<string>();

            foreach (Section section in Sections)
            {
                lines.Add(string.Join("|",
                    Encode(section.SectionCode),
                    Encode(section.ProgramCode),
                    section.YearLevel.ToString()));
            }

            File.WriteAllLines(FilePath("sections.txt"), lines);
        }

        // saves the class schedules in schedules.txt
        private void SaveSchedules()
        {
            List<string> lines = new List<string>();

            foreach (Schedule schedule in Schedules)
            {
                lines.Add(string.Join("|",
                    Encode(schedule.ScheduleId),
                    Encode(schedule.SubjectCode),
                    Encode(schedule.SectionCode),
                    Encode(schedule.TeacherUsername),
                    Encode(schedule.Room),
                    Encode(schedule.Day),
                    FormatTime(schedule.StartTime),
                    FormatTime(schedule.EndTime),
                    Encode(schedule.Type)));
            }

            File.WriteAllLines(FilePath("schedules.txt"), lines);
        }

        // saves the student loads that were generated
        private void SaveStudentLoads()
        {
            List<string> lines = new List<string>();

            foreach (StudentLoad load in StudentLoads)
            {
                lines.Add(string.Join("|",
                    Encode(load.StudentUsername),
                    Encode(load.SubjectCode),
                    load.Units.ToString(),
                    Encode(load.ScheduleId)));
            }

            File.WriteAllLines(FilePath("studentloads.txt"), lines);
        }

        // loads all the saved records when the program starts
        private void LoadAllData()
        {
            LoadUsers();
            LoadPrograms();
            LoadSubjects();
            LoadSections();
            LoadSchedules();
            LoadStudentLoads();
            LoadStudentEnrollmentModes();
        }

        // reads the accounts from accounts.txt
        private void LoadUsers()
        {
            string path = FilePath("accounts.txt");

            if (!File.Exists(path)) return;

            foreach (string line in File.ReadAllLines(path))
            {
                // empty lines are ignored
                if (string.IsNullOrWhiteSpace(line)) continue;

                try
                {
                    string[] data = line.Split('|');

                    // a correct line should have 7 parts
                    if (data.Length != 7)
                    {
                        skippedLines++;
                        continue;
                    }

                    Users.Add(new User(
                        Decode(data[0]), Decode(data[1]),
                        Decode(data[2]), Decode(data[3]),
                        Decode(data[4]), Decode(data[5]),
                        Decode(data[6])));
                }
                catch
                {
                    skippedLines++;
                }
            }
        }

        // reads the saved programs
        private void LoadPrograms()
        {
            string path = FilePath("programs.txt");

            if (!File.Exists(path)) return;

            foreach (string line in File.ReadAllLines(path))
            {
                // empty lines are ignored
                if (string.IsNullOrWhiteSpace(line)) continue;

                try
                {
                    string[] data = line.Split('|');

                    if (data.Length != 2)
                    {
                        skippedLines++;
                        continue;
                    }

                    Programs.Add(new AcademicProgram(
                        Decode(data[0]), Decode(data[1])));
                }
                catch
                {
                    skippedLines++;
                }
            }
        }

        // reads the saved subjects
        private void LoadSubjects()
        {
            string path = FilePath("subjects.txt");

            if (!File.Exists(path)) return;

            foreach (string line in File.ReadAllLines(path))
            {
                // empty lines are ignored
                if (string.IsNullOrWhiteSpace(line)) continue;

                try
                {
                    string[] data = line.Split('|');

                    if (data.Length != 9)
                    {
                        skippedLines++;
                        continue;
                    }

                    Subjects.Add(new Subject(
                        Decode(data[0]), Decode(data[1]),
                        int.Parse(data[2]), int.Parse(data[3]),
                        int.Parse(data[4]), int.Parse(data[5]),
                        Decode(data[6]),
                        int.Parse(data[7]), int.Parse(data[8])));
                }
                catch
                {
                    skippedLines++;
                }
            }
        }

        // reads the saved sections
        private void LoadSections()
        {
            string path = FilePath("sections.txt");

            if (!File.Exists(path)) return;

            foreach (string line in File.ReadAllLines(path))
            {
                // empty lines are ignored
                if (string.IsNullOrWhiteSpace(line)) continue;

                try
                {
                    string[] data = line.Split('|');

                    if (data.Length != 3)
                    {
                        skippedLines++;
                        continue;
                    }

                    Sections.Add(new Section(
                        Decode(data[0]), Decode(data[1]),
                        int.Parse(data[2])));
                }
                catch
                {
                    skippedLines++;
                }
            }
        }

        // reads the saved class schedules
        private void LoadSchedules()
        {
            string path = FilePath("schedules.txt");

            if (!File.Exists(path)) return;

            foreach (string line in File.ReadAllLines(path))
            {
                // empty lines are ignored
                if (string.IsNullOrWhiteSpace(line)) continue;

                try
                {
                    string[] data = line.Split('|');

                    if (data.Length != 9)
                    {
                        skippedLines++;
                        continue;
                    }

                    // the times in the file are like 9:00 AM or 1:30 PM
                    if (!TryParseTime(data[6], out TimeSpan start) ||
                        !TryParseTime(data[7], out TimeSpan end))
                    {
                        skippedLines++;
                        continue;
                    }

                    Schedules.Add(new Schedule(
                        Decode(data[0]), Decode(data[1]),
                        Decode(data[2]), Decode(data[3]),
                        Decode(data[4]), Decode(data[5]),
                        start, end, Decode(data[8])));
                }
                catch
                {
                    skippedLines++;
                }
            }
        }

        // reads the saved student loads
        private void LoadStudentLoads()
        {
            string path = FilePath("studentloads.txt");

            if (!File.Exists(path)) return;

            foreach (string line in File.ReadAllLines(path))
            {
                // empty lines are ignored
                if (string.IsNullOrWhiteSpace(line)) continue;

                try
                {
                    string[] data = line.Split('|');

                    if (data.Length != 4)
                    {
                        skippedLines++;
                        continue;
                    }

                    StudentLoads.Add(new StudentLoad(
                        Decode(data[0]), Decode(data[1]),
                        int.Parse(data[2]), Decode(data[3])));
                }
                catch
                {
                    skippedLines++;
                }
            }
        }

        // Saves upper-year enrollment mode separately so accounts.txt stays unchanged.
        private void SaveStudentEnrollmentModes()
        {
            List<string> lines = StudentEnrollmentModes
                .Select(entry => Encode(entry.Key) + "|" + Encode(entry.Value))
                .ToList();
            File.WriteAllLines(FilePath("studentmodes.txt"), lines);
        }

        private void LoadStudentEnrollmentModes()
        {
            string path = FilePath("studentmodes.txt");
            if (!File.Exists(path)) return;

            foreach (string line in File.ReadAllLines(path))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] data = line.Split('|');
                if (data.Length == 2)
                    StudentEnrollmentModes[Decode(data[0])] = Decode(data[1]);
            }
        }

        public string GetStudentEnrollmentMode(string username)
        {
            if (StudentEnrollmentModes.TryGetValue(username, out string mode))
                return mode;
            return "Flexible"; // Existing upper-year students keep their current behavior.
        }

        // Lets an upper-year student choose between automatic block enrollment and flexible enrollment.
        public void ChangeStudentEnrollmentMode(string username)
        {
            User student = Users.FirstOrDefault(u =>
                u.Username.Equals(username, StringComparison.OrdinalIgnoreCase));
            if (student == null) return;

            Console.WriteLine("\nENROLLMENT MODE");
            Console.WriteLine("Current mode: " + GetStudentEnrollmentMode(username));
            Console.WriteLine("1. Block Section Mode");
            Console.WriteLine("2. Non-Block Mode");
            Console.Write("Choose a mode (0 to cancel): ");
            string choice = Console.ReadLine();

            if (choice == "1")
            {
                if (EnrollInOwnBlockAutomatically(student))
                {
                    StudentEnrollmentModes[username] = "Block";
                    SaveStudentEnrollmentModes();
                    ShowSuccess("Block Section Mode enabled. Your block subjects were loaded automatically.");
                }
            }
            else if (choice == "2")
            {
                StudentLoads.RemoveAll(l => l.StudentUsername.Equals(username,
                    StringComparison.OrdinalIgnoreCase));
                SaveStudentLoads();
                StudentEnrollmentModes[username] = "Flexible";
                SaveStudentEnrollmentModes();
                ShowSuccess("Non-Block Mode enabled. You can now build your schedule subject by subject.");
            }
            else if (choice != "0")
            {
                ShowError("Invalid choice.");
            }
        }

        // Creates one load per subject from the student's own block section.
        // It checks all capacities and schedule conflicts before saving anything.
        private bool EnrollInOwnBlockAutomatically(User student)
        {
            int yearLevel = GetStudentYearLevel(student);
            List<Schedule> blockSchedules = Schedules
                .Where(s => s.SectionCode.Equals(student.SectionCode,
                    StringComparison.OrdinalIgnoreCase))
                .Where(s => Subjects.Any(sub =>
                    sub.SubjectCode.Equals(s.SubjectCode, StringComparison.OrdinalIgnoreCase)
                    && sub.ProgramCode.Equals(student.ProgramCode, StringComparison.OrdinalIgnoreCase)
                    && sub.YearLevel == yearLevel))
                .ToList();

            if (blockSchedules.Count == 0)
            {
                ShowError("No subjects or schedules are configured for your assigned block.");
                return false;
            }

            foreach (var group in blockSchedules.GroupBy(s => s.SubjectCode,
                StringComparer.OrdinalIgnoreCase))
            {
                List<Schedule> classes = group.ToList();
                int enrolled = StudentLoads
                    .Where(l => !l.StudentUsername.Equals(student.Username, StringComparison.OrdinalIgnoreCase))
                    .Where(l => l.SubjectCode.Equals(group.Key, StringComparison.OrdinalIgnoreCase))
                    .Where(l => l.ScheduleId.Split('/').Any(id => classes.Any(c =>
                        c.ScheduleId.Equals(id, StringComparison.OrdinalIgnoreCase))))
                    .Select(l => l.StudentUsername)
                    .Distinct(StringComparer.OrdinalIgnoreCase).Count();

                if (enrolled >= 50)
                {
                    ShowError("Cannot switch to Block Section Mode: " + group.Key + " in " +
                        student.SectionCode + " is already full (50/50).");
                    return false;
                }
            }

            for (int i = 0; i < blockSchedules.Count; i++)
            {
                for (int j = i + 1; j < blockSchedules.Count; j++)
                {
                    if (!blockSchedules[i].SubjectCode.Equals(blockSchedules[j].SubjectCode,
                        StringComparison.OrdinalIgnoreCase)
                        && blockSchedules[i].Overlaps(blockSchedules[j]))
                    {
                        ShowError("Cannot switch to Block Section Mode because the block has overlapping schedules. Ask the administrator to correct the timetable.");
                        return false;
                    }
                }
            }

            List<StudentLoad> newLoads = new List<StudentLoad>();
            foreach (var group in blockSchedules.GroupBy(s => s.SubjectCode,
                StringComparer.OrdinalIgnoreCase))
            {
                Subject subject = Subjects.FirstOrDefault(sub =>
                    sub.SubjectCode.Equals(group.Key, StringComparison.OrdinalIgnoreCase));
                if (subject == null) continue;
                newLoads.Add(new StudentLoad(student.Username, subject.SubjectCode,
                    subject.Units, string.Join("/", group.Select(s => s.ScheduleId))));
            }

            StudentLoads.RemoveAll(l => l.StudentUsername.Equals(student.Username,
                StringComparison.OrdinalIgnoreCase));
            StudentLoads.AddRange(newLoads);
            SaveStudentLoads();
            return true;
        }

        // saves everything before the program closes
        public void SaveAllData()
        {
            SaveUsers();
            SavePrograms();
            SaveSubjects();
            SaveSections();
            SaveSchedules();
            SaveStudentLoads();
            SaveStudentEnrollmentModes();
        }

        // Checks whether an Admin account already exists.
        public bool HasAdminAccount()
        {
            return Users.Any(u => u.Role == "Admin");
        }

        // Creates the first Admin account after the owner enters their own credentials.
        public bool CreateInitialAdminAccount(string username, string password,
            string fullName)
        {
            if (HasAdminAccount() ||
                Users.Any(u => u.Username.Equals(username,
                    StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }

            Users.Add(new User(
                "A001", username, password, fullName, "Admin"));
            SaveUsers();
            return true;
        }

        // Adds the three initial academic programs when no programs are saved.
        // The first Admin account is created interactively on the first launch.
        private void AddDefaultData()
        {
            if (!Programs.Any())
            {
                Programs.Add(new AcademicProgram(
                    "CPE", "BS Computer Engineering"));

                Programs.Add(new AcademicProgram(
                    "EE", "BS Electrical Engineering"));

                Programs.Add(new AcademicProgram(
                    "ME", "BS Mechanical Engineering"));

                SavePrograms();
            }
        }

        // Adds the initial curriculum, sections, and timetable for CPE, EE, and ME.
        // This setup deliberately creates no teacher accounts, student accounts, or student loads.
        private void AddInitialAcademicRecords()
        {
            string[] subjectData =
            {
                "CPE131|Computer Engineering as a Discipline|1|0|1|0|CPE|1|1",
                "CPE161|Programming Logic and Design 1|2|3|2|1|CPE|1|1",
                "CPE162|Programming Logic and Design 2|2|3|2|1|CPE|1|2",
                "CPE261|Object Oriented Programming 1 for CPE|2|3|2|1|CPE|2|1",
                "CPE264|Data Structures and Algorithm for CPE|2|6|2|2|CPE|2|2",
                "CPE361|Logic Circuits and Design|3|3|3|1|CPE|3|1",
                "CPE461|Embedded Systems|3|3|3|1|CPE|4|1",

                "EE181|Orientation to EE|0|3|0|1|EE|1|1",
                "EE231|Electrical Circuits 1, lec|3|0|3|0|EE|2|1",
                "EE281|Electrical Circuits 1, lab|0|3|0|1|EE|2|1",
                "EE351|Electrical Machines 1, lec|2|0|2|0|EE|3|1",
                "EE361|Numerical Methods and Analysis|2|3|2|1|EE|3|1",
                "EE461|Electrical System Design|2|3|2|1|EE|4|1",
                "EE462|Power System Analysis|3|3|3|1|EE|4|2",

                "ME111|Orientation to ME|1|0|1|0|ME|1|1",
                "ME231|Thermodynamics 1|3|0|3|0|ME|2|1",
                "ME281|Computer Application for ME|0|3|0|1|ME|2|1",
                "ME363|Machine Elements|2|3|2|1|ME|3|1",
                "ME461|Airconditioning and Ventilation Systems|3|3|3|1|ME|4|1",
                "ME481|Mechanical Engineering Lab 2|0|6|0|2|ME|4|1"
            };

            string[] sectionData =
            {
                "H1|CPE|1", "H2|CPE|1", "H3|CPE|2", "H4|CPE|2",
                "H5|CPE|3", "H6|CPE|3", "H7|CPE|4",

                "K1|EE|1", "K2|EE|1", "K3|EE|2", "K4|EE|2",
                "K5|EE|3", "K6|EE|3", "K7|EE|4",

                "P1|ME|1", "P2|ME|1", "P3|ME|2",
                "P4|ME|3", "P5|ME|3", "P6|ME|4"
            };

            string[] scheduleData =
            {
                "SCH001|CPE162|H2|T001|CPE-RM101|Monday|7:00 AM|9:00 AM|Lec",
                "SCH002|CPE162|H2|T001|CPE-LAB1|Thursday|7:00 AM|10:00 AM|Lab",
                "SCH003|CPE264|H4|T001|CPE-RM102|Tuesday|7:00 AM|9:00 AM|Lec",
                "SCH004|CPE264|H4|T001|CPE-LAB1|Friday|7:00 AM|1:00 PM|Lab",
                "SCH005|CPE361|H5|T001|CPE-RM103|Wednesday|7:00 AM|10:00 AM|Lec",
                "SCH006|CPE361|H5|T001|CPE-LAB1|Saturday|7:00 AM|10:00 AM|Lab",
                "SCH007|CPE461|H7|T001|CPE-RM104|Monday|10:00 AM|1:00 PM|Lec",
                "SCH008|CPE461|H7|T001|CPE-LAB1|Thursday|10:00 AM|1:00 PM|Lab",
                "SCH009|EE181|K1|T002|EE-LAB1|Friday|7:00 AM|10:00 AM|Lab",
                "SCH010|EE231|K3|T002|EE-RM201|Wednesday|7:00 AM|10:00 AM|Lec",
                "SCH011|EE281|K3|T002|EE-LAB1|Thursday|7:00 AM|10:00 AM|Lab",
                "SCH012|EE351|K5|T002|EE-RM202|Tuesday|7:00 AM|9:00 AM|Lec",
                "SCH013|EE462|K7|T002|EE-RM203|Wednesday|10:00 AM|1:00 PM|Lec",
                "SCH014|EE462|K7|T002|EE-LAB1|Saturday|10:00 AM|1:00 PM|Lab",
                "SCH015|ME111|P1|T003|ME-RM301|Monday|7:00 AM|8:00 AM|Lec",
                "SCH016|ME231|P3|T003|ME-RM302|Tuesday|7:00 AM|10:00 AM|Lec",
                "SCH017|ME281|P3|T003|ME-LAB1|Saturday|7:00 AM|10:00 AM|Lab",
                "SCH018|ME363|P4|T003|ME-RM303|Monday|8:00 AM|10:00 AM|Lec",
                "SCH019|ME363|P4|T003|ME-LAB1|Thursday|8:00 AM|11:00 AM|Lab",
                "SCH020|ME481|P6|T003|ME-LAB1|Friday|7:00 AM|1:00 PM|Lab"
            };

            if (Subjects.Count == 0)
            {
                foreach (string line in subjectData)
                {
                    string[] part = line.Split('|');
                    Subjects.Add(new Subject(part[0], part[1],
                        int.Parse(part[2]), int.Parse(part[3]),
                        int.Parse(part[4]), int.Parse(part[5]), part[6],
                        int.Parse(part[7]), int.Parse(part[8])));
                }
                SaveSubjects();
            }

            if (Sections.Count == 0)
            {
                foreach (string line in sectionData)
                {
                    string[] part = line.Split('|');
                    Sections.Add(new Section(part[0], part[1], int.Parse(part[2])));
                }
                SaveSections();
            }

            if (Schedules.Count == 0)
            {
                foreach (string line in scheduleData)
                {
                    string[] part = line.Split('|');
                    TryParseTime(part[6], out TimeSpan start);
                    TryParseTime(part[7], out TimeSpan end);

                    // TeacherUsername is blank until the Admin assigns a real teacher.
                    Schedules.Add(new Schedule(part[0], part[1], part[2],
                        "", part[4], part[5], start, end, part[8]));
                }
                SaveSchedules();
            }
        }

        // the batch year is calculated from the section year level
        public int GetBatchYear(int yearLevel)
        {
            return 2027 - yearLevel;
        }

        // makes the ID number of a new student, like 2026-0001
        // this ID is also the username of the student
        public string GenerateStudentId(int yearLevel)
        {
            int year = GetBatchYear(yearLevel);
            int highest = 0;

            foreach (User user in Users)
            {
                if (user.Role == "Student" &&
                    user.Username.StartsWith(year + "-") &&
                    int.TryParse(user.Username.Substring(5), out int number) &&
                    number > highest)
                {
                    highest = number;
                }
            }

            return year + "-" + (highest + 1).ToString("D4");
        }

        // makes the username of a new teacher, like T001
        public string GenerateTeacherUsername()
        {
            int highest = 0;

            foreach (User user in Users)
            {
                if (user.Role == "Teacher" &&
                    user.Username.StartsWith("T") &&
                    int.TryParse(user.Username.Substring(1), out int number) &&
                    number > highest)
                {
                    highest = number;
                }
            }

            return "T" + (highest + 1).ToString("D3");
        }

        // looks for the biggest schedule number (SCH001, SCH002, ...) and adds 1
        private int GetNextScheduleNumber()
        {
            int highest = 0;

            foreach (Schedule schedule in Schedules)
            {
                if (schedule.ScheduleId.StartsWith("SCH") &&
                    int.TryParse(schedule.ScheduleId.Substring(3), out int number) &&
                    number > highest)
                {
                    highest = number;
                }
            }

            return highest + 1;
        }

        // looks for the biggest user number (U001, U002, ...) and adds 1
        // this way a new account never gets an ID that is already used,
        // even if an account was deleted before
        private int GetNextUserNumber()
        {
            int highest = 0;

            foreach (User user in Users)
            {
                if (user.UserId.StartsWith("U") &&
                    int.TryParse(user.UserId.Substring(1), out int number) &&
                    number > highest)
                {
                    highest = number;
                }
            }

            return highest + 1;
        }

        // makes a new account, but first checks if the username is already taken
        public bool CreateAccount(string username, string password,
            string fullName, string role, string programCode,
            string sectionCode)
        {
            if (Users.Any(u =>
                u.Username.Equals(username,
                    StringComparison.OrdinalIgnoreCase)))
            {
                ShowError("Username already exists.");
                return false;
            }

            string id = "U" + GetNextUserNumber().ToString("D3");

            Users.Add(new User(id, username, password, fullName,
                role, programCode, sectionCode));

            SaveUsers();

            ShowSuccess("Account successfully created. (ID: " + id + ")");
            return true;
        }

        public bool DeleteAccount(string username)
        {
            User account = Users.FirstOrDefault(u =>
                u.Username.Equals(username,
                    StringComparison.OrdinalIgnoreCase));

            if (account == null)
            {
                ShowError("Account not found.");
                return false;
            }

            if (account.Role == "Admin")
            {
                ShowError("Admin accounts cannot be deleted.");
                return false;
            }

            if (account.Role == "Teacher" &&
                Schedules.Any(s => s.TeacherUsername.Equals(
                    account.Username,
                    StringComparison.OrdinalIgnoreCase)))
            {
                ShowError(
                    "Cannot delete this teacher because they have assigned schedules.");
                return false;
            }

            if (account.Role == "Student")
            {
                StudentLoads.RemoveAll(l =>
                    l.StudentUsername.Equals(account.Username,
                        StringComparison.OrdinalIgnoreCase));
            }

            Users.Remove(account);

            SaveUsers();
            SaveStudentLoads();

            ShowSuccess("Account successfully deleted.");
            return true;
        }


        // gives the year level of a section (0 if the section is not found)
        private int GetYearLevel(string sectionCode)
        {
            Section section = Sections.FirstOrDefault(s =>
                s.SectionCode.Equals(sectionCode,
                    StringComparison.OrdinalIgnoreCase));

            if (section == null)
                return 0;

            return section.YearLevel;
        }

        // gives the name of a year level (1 = 1st, 2 = 2nd, ...)
        public static string YearName(int yearLevel)
        {
            if (yearLevel == 1) return "1st";
            if (yearLevel == 2) return "2nd";
            if (yearLevel == 3) return "3rd";
            return yearLevel + "th";
        }

        // shows all accounts in one table, separated by account type
        public void DisplayAccounts()
        {
            Console.WriteLine();

            string[] roles = { "Admin", "Teacher", "Student" };

            List<User> shown = Users
                .Where(u => roles.Contains(u.Role, StringComparer.OrdinalIgnoreCase))
                .ToList();

            if (shown.Count == 0)
            {
                Console.WriteLine("No accounts found.");
                return;
            }

            Table table = MakeTable("ALL ACCOUNTS (" + shown.Count + ")",
                "ID", "Username / ID No.", "Full Name", "Role",
                "Program", "Section");

            foreach (string role in roles)
            {
                List<User> group = shown
                    .Where(u => u.Role.Equals(role, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                // This row acts as a divider and heading for each account type.
                AddRow(table, "===== " + role.ToUpper() + " ACCOUNTS (" +
                    group.Count + ") =====", "", "", "", "", "");

                if (group.Count == 0)
                {
                    AddRow(table, "No " + role.ToLower() + " accounts.", "", "", "", "", "");
                }
                else
                {
                    foreach (User user in group)
                    {
                        AddRow(table, user.UserId, user.Username, user.FullName,
                            user.Role, user.ProgramCode, user.SectionCode);
                    }
                }
            }

            AnsiConsole.Write(table);
        }

        // shows all registered academic programs
        public void DisplayPrograms()
        {
            Console.WriteLine();

            if (Programs.Count == 0)
            {
                Console.WriteLine("No programs available.");
                return;
            }

            Table table = MakeTable("ACADEMIC PROGRAMS",
                "Code", "Program");

            foreach (AcademicProgram program in Programs)
            {
                AddRow(table, program.Code, program.Name);
            }

            AnsiConsole.Write(table);
        }

        // adds a new subject under a program
        public bool AddSubject(string code, string name,
            int lecHours, int labHours, int lecUnits, int labUnits,
            string programCode, int yearLevel, int semester)
        {
            // subject codes are always saved in capital letters
            code = code.Trim().ToUpper();
            programCode = programCode.Trim().ToUpper();

            if (Subjects.Any(s =>
                s.SubjectCode.Equals(code,
                    StringComparison.OrdinalIgnoreCase)))
            {
                ShowError("Subject code already exists.");
                return false;
            }

            if (!Programs.Any(p =>
                p.Code.Equals(programCode,
                    StringComparison.OrdinalIgnoreCase)))
            {
                ShowError("Academic program not found.");
                return false;
            }

            // a subject must have a lecture or a lab (or both)
            if (lecHours + labHours <= 0)
            {
                ShowError("A subject needs at least 1 lecture or lab hour.");
                return false;
            }

            if (yearLevel < 1 || yearLevel > 4)
            {
                ShowError("Year level must be from 1 to 4.");
                return false;
            }

            if (semester < 1 || semester > 2)
            {
                ShowError("Semester must be 1 or 2.");
                return false;
            }

            Subjects.Add(new Subject(code, name, lecHours, labHours,
                lecUnits, labUnits, programCode, yearLevel, semester));

            SaveSubjects();
            ShowSuccess("Subject added successfully.");
            return true;
        }

        // shows all the subjects with their hours, units and program
        public void DisplaySubjects()
        {
            Console.WriteLine();

            if (Subjects.Count == 0)
            {
                Console.WriteLine("No subjects added yet.");
                return;
            }

            Table table = MakeTable("SUBJECTS",
                "Code", "Subject Name", "Program", "Year", "Sem",
                "Lec Hrs", "Lab Hrs", "Lec Units", "Lab Units", "Total Units");

            foreach (Subject subject in Subjects)
            {
                AddRow(table, subject.SubjectCode, subject.SubjectName,
                    subject.ProgramCode, Ordinal(subject.YearLevel),
                    Ordinal(subject.Semester),
                    subject.LecHours.ToString(), subject.LabHours.ToString(),
                    subject.LecUnits.ToString(), subject.LabUnits.ToString(),
                    subject.Units.ToString());
            }

            AnsiConsole.Write(table);
        }

        // gives an ordinal label for a year level or semester
        public static string Ordinal(int number)
        {
            if (number == 1) return "1st";
            if (number == 2) return "2nd";
            if (number == 3) return "3rd";
            return number + "th";
        }

        // Returns the section prefix. Existing prefixes are kept for compatibility;
        // newly added programs use their full program code as the prefix.
        public string GetSectionPrefix(string programCode)
        {
            programCode = programCode.Trim().ToUpperInvariant();
            if (programCode == "CPE") return "H";
            if (programCode == "EE") return "K";
            if (programCode == "ME") return "P";
            return programCode;
        }

        // Validates a unique section code using its program's prefix.
        public bool IsValidSectionCode(string code, string programCode)
        {
            code = code.Trim().ToUpperInvariant();
            programCode = programCode.Trim().ToUpperInvariant();
            string prefix = GetSectionPrefix(programCode);

            if (string.IsNullOrWhiteSpace(prefix) || !code.StartsWith(prefix) ||
                !int.TryParse(code.Substring(prefix.Length), out int sectionNumber) ||
                sectionNumber <= 0)
            {
                ShowError("Invalid section code for " + programCode + ".");
                Console.WriteLine("Use a code such as " + prefix + "1, " + prefix + "2, or " + prefix + "3.");
                return false;
            }

            if (Sections.Any(s => s.SectionCode.Equals(code, StringComparison.OrdinalIgnoreCase)))
            {
                ShowError("Section already exists.");
                return false;
            }
            return true;
        }

        // makes a new section
        public bool AddSection(string code, string programCode,
            int yearLevel)
        {
            code = code.Trim().ToUpper();
            programCode = programCode.Trim().ToUpper();

            if (!Programs.Any(p =>
                p.Code.Equals(programCode,
                    StringComparison.OrdinalIgnoreCase)))
            {
                ShowError("Program not found.");
                return false;
            }

            if (yearLevel < 1 || yearLevel > 4)
            {
                ShowError("Year level must be from 1 to 4.");
                return false;
            }

            if (!IsValidSectionCode(code, programCode))
                return false;

            Sections.Add(new Section(code, programCode, yearLevel));

            SaveSections();
            ShowSuccess("Section added successfully.");
            return true;
        }

        // shows all the sections
        public void DisplaySections()
        {
            Console.WriteLine();

            if (Sections.Count == 0)
            {
                Console.WriteLine("No sections added yet.");
                return;
            }

            Table table = MakeTable("SECTIONS",
                "Section", "Program", "Year Level", "Batch (ID starts with)");

            foreach (Section section in Sections)
            {
                AddRow(table, section.SectionCode, section.ProgramCode,
                    Ordinal(section.YearLevel),
                    GetBatchYear(section.YearLevel).ToString());
            }

            AnsiConsole.Write(table);
        }

        // the 3 day patterns for classes
        // the first day is for the lecture and the second day is for the lab
        public static readonly string[] DayPatterns =
            { "Mon/Thu", "Tue/Fri", "Wed/Sat" };

        // gives the 2 days of a pattern (example: "Mon/Thu" gives Monday and Thursday)
        public string[] GetPatternDays(string pattern)
        {
            if (pattern == "Mon/Thu")
                return new string[] { "Monday", "Thursday" };
            else if (pattern == "Tue/Fri")
                return new string[] { "Tuesday", "Friday" };
            else if (pattern == "Wed/Sat")
                return new string[] { "Wednesday", "Saturday" };

            return null;
        }

        // checks if a section already has a schedule for a subject
        public bool HasSchedule(string subjectCode, string sectionCode)
        {
            return Schedules.Any(s =>
                s.SubjectCode.Equals(subjectCode,
                    StringComparison.OrdinalIgnoreCase)
                && s.SectionCode.Equals(sectionCode,
                    StringComparison.OrdinalIgnoreCase));
        }

        // compares one new schedule to all the saved ones
        // gives the error message if there is a conflict, or "" if there is none
        private string FindConflict(Schedule newSchedule)
        {
            foreach (Schedule existing in Schedules)
            {
                if (!newSchedule.Overlaps(existing))
                    continue;

                if (existing.TeacherUsername.Equals(
                    newSchedule.TeacherUsername,
                    StringComparison.OrdinalIgnoreCase))
                {
                    return "Conflict: Teacher already has a class at that time.";
                }

                if (existing.Room.Equals(
                    newSchedule.Room, StringComparison.OrdinalIgnoreCase))
                {
                    return "Conflict: Room is already occupied.";
                }

                if (existing.SectionCode.Equals(
                    newSchedule.SectionCode, StringComparison.OrdinalIgnoreCase))
                {
                    return "Conflict: Section already has a class.";
                }
            }

            return "";
        }

        // adds the lecture and/or the lab of a subject for a section
        // (a subject has a lecture if its lec hours are more than 0,
        // and a lab if its lab hours are more than 0)
        // the lecture is on the first day of the pattern and the lab is on the second
        // the end time is the start time + the hours of the subject
        // nothing is saved if the lecture or the lab has a conflict
        public bool AddSchedule(string subjectCode, string sectionCode,
            string teacherUsername, string pattern,
            string lecRoom, TimeSpan lecStart,
            string labRoom, TimeSpan labStart)
        {
            Subject subject = Subjects.FirstOrDefault(s =>
                s.SubjectCode.Equals(subjectCode,
                    StringComparison.OrdinalIgnoreCase));

            Section section = Sections.FirstOrDefault(s =>
                s.SectionCode.Equals(sectionCode,
                    StringComparison.OrdinalIgnoreCase));

            User teacher = Users.FirstOrDefault(u =>
                u.Username.Equals(teacherUsername,
                    StringComparison.OrdinalIgnoreCase)
                && u.Role == "Teacher");

            if (subject == null || section == null || teacher == null)
            {
                ShowError("Invalid subject, section, or teacher.");
                return false;
            }

            if (subject.ProgramCode != section.ProgramCode)
            {
                ShowError(
                    "Subject and section must belong to the same program.");
                return false;
            }

            // the subject must be for the same year level as the section
            // (the semester can be different, for example for retakes or early subjects)
            if (subject.YearLevel != section.YearLevel)
            {
                ShowError(subject.SubjectCode + " is a " +
                    Ordinal(subject.YearLevel) + " year subject, but section " +
                    section.SectionCode + " is " +
                    Ordinal(section.YearLevel) + " year.");
                return false;
            }

            string[] days = GetPatternDays(pattern);

            if (days == null)
            {
                ShowError("Invalid day pattern.");
                return false;
            }

            if (HasSchedule(subject.SubjectCode, section.SectionCode))
            {
                ShowError("This subject already has a schedule for this section.");
                return false;
            }

            int number = GetNextScheduleNumber();
            List<Schedule> newSchedules = new List<Schedule>();

            if (subject.LecHours > 0)
            {
                if (string.IsNullOrWhiteSpace(lecRoom))
                {
                    ShowError("A lecture room is needed.");
                    return false;
                }

                newSchedules.Add(new Schedule(
                    "SCH" + number.ToString("D3"),
                    subject.SubjectCode, section.SectionCode,
                    teacher.Username, lecRoom, days[0],
                    lecStart, lecStart + TimeSpan.FromHours(subject.LecHours),
                    "Lec"));

                number++;
            }

            if (subject.LabHours > 0)
            {
                if (string.IsNullOrWhiteSpace(labRoom))
                {
                    ShowError("A lab room is needed.");
                    return false;
                }

                newSchedules.Add(new Schedule(
                    "SCH" + number.ToString("D3"),
                    subject.SubjectCode, section.SectionCode,
                    teacher.Username, labRoom, days[1],
                    labStart, labStart + TimeSpan.FromHours(subject.LabHours),
                    "Lab"));
            }

            // checks the new schedules first, so nothing is saved if one has a problem
            foreach (Schedule item in newSchedules)
            {
                string name = item.Type == "Lec" ? "Lecture" : "Lab";

                if (item.EndTime >= TimeSpan.FromHours(24))
                {
                    ShowError(name + " would end at or after midnight. Choose an earlier start time.");
                    return false;
                }

                string problem = FindConflict(item);

                if (problem != "")
                {
                    ShowError(name + " schedule - " + problem);
                    return false;
                }
            }

            Schedules.AddRange(newSchedules);
            SaveSchedules();

            ShowSuccess("Schedule added successfully.");

            // updates the student loads automatically so the admin
            // doesn't need to generate them again by hand
            GenerateStudentLoads(false);
            Console.WriteLine("Student loads were updated automatically.");

            return true;
        }

        // shows all the class schedules in one big table,
        // separated by program (like the accounts table)
        public void DisplaySchedules()
        {
            Console.WriteLine();

            if (Schedules.Count == 0)
            {
                Console.WriteLine("No class schedules added yet.");
                return;
            }

            Table table = MakeTable("ALL CLASS SCHEDULES (" + Schedules.Count + ")",
                "ID", "Subject", "Type", "Section", "Teacher",
                "Room", "Day", "Start", "End");

            foreach (AcademicProgram program in Programs)
            {
                // the program of a schedule comes from its section
                List<Schedule> group = Schedules.Where(sch =>
                {
                    Section section = Sections.FirstOrDefault(sec =>
                        sec.SectionCode.Equals(sch.SectionCode,
                            StringComparison.OrdinalIgnoreCase));

                    return section != null &&
                        section.ProgramCode == program.Code;
                }).ToList();

                // This row acts as a divider and heading for each program.
                AddRow(table, "===== " + program.Code + " SCHEDULES (" +
                    group.Count + ") =====", "", "", "", "", "", "", "", "");

                if (group.Count == 0)
                {
                    AddRow(table, "No " + program.Code + " schedules.",
                        "", "", "", "", "", "", "", "");
                }
                else
                {
                    foreach (Schedule schedule in group)
                    {
                        AddRow(table,
                            schedule.ScheduleId,
                            schedule.SubjectCode,
                            schedule.Type,
                            schedule.SectionCode,
                            schedule.TeacherUsername,
                            schedule.Room,
                            schedule.Day,
                            FormatTime(schedule.StartTime),
                            FormatTime(schedule.EndTime));
                    }
                }
            }

            AnsiConsole.Write(table);
        }


        // Gets the year level using the student's original year-level section.
        public int GetStudentYearLevel(User student)
        {
            Section section = Sections.FirstOrDefault(s =>
                s.SectionCode.Equals(student.SectionCode,
                    StringComparison.OrdinalIgnoreCase));
            return section == null ? 1 : section.YearLevel;
        }

        // Counts students enrolled in one subject under one section.
        // Capacity is tracked separately for each subject-section combination.
        private int GetSubjectSectionEnrollmentCount(string subjectCode, List<Schedule> sectionClasses)
        {
            return StudentLoads
                .Where(l => l.SubjectCode.Equals(subjectCode, StringComparison.OrdinalIgnoreCase))
                .Where(l => l.ScheduleId.Split('/')
                    .Any(id => sectionClasses.Any(c =>
                        c.ScheduleId.Equals(id, StringComparison.OrdinalIgnoreCase))))
                .Select(l => l.StudentUsername)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count();
        }

        // Lets upper-year students enroll in one subject at a time.
        // Each subject can use a different section.
        public void BuildStudentSchedule(string username)
        {
            User student = Users.FirstOrDefault(u =>
                u.Username.Equals(username, StringComparison.OrdinalIgnoreCase));

            if (student == null) return;

            int yearLevel = GetStudentYearLevel(student);
            if (GetStudentEnrollmentMode(username) == "Block")
            {
                ShowError("You are in Block Section Mode. Switch to Non-Block Mode to choose subjects individually.");
                return;
            }
            if (yearLevel < 2)
            {
                ShowError("Schedule building is available for 2nd year students and above.");
                return;
            }

            // Only show subjects that are actually scheduled for this
            // program and year level. Subjects offered in the student's own
            // block are listed first, but subjects offered by other blocks
            // are also available for selection.
            List<Subject> availableSubjects = Subjects
                .Where(s => s.ProgramCode.Equals(student.ProgramCode,
                    StringComparison.OrdinalIgnoreCase)
                    && s.YearLevel == yearLevel)
                .Where(s => Schedules.Any(schedule =>
                    schedule.SubjectCode.Equals(s.SubjectCode,
                        StringComparison.OrdinalIgnoreCase)
                    && Sections.Any(section =>
                        section.SectionCode.Equals(schedule.SectionCode,
                            StringComparison.OrdinalIgnoreCase)
                        && section.ProgramCode.Equals(student.ProgramCode,
                            StringComparison.OrdinalIgnoreCase)
                        && section.YearLevel == yearLevel)))
                .OrderBy(s => Schedules.Any(schedule =>
                    schedule.SubjectCode.Equals(s.SubjectCode,
                        StringComparison.OrdinalIgnoreCase)
                    && schedule.SectionCode.Equals(student.SectionCode,
                        StringComparison.OrdinalIgnoreCase)) ? 0 : 1)
                .ThenBy(s => s.SubjectCode)
                .ToList();

            if (availableSubjects.Count == 0)
            {
                ShowError("No subjects are available for your year level.");
                return;
            }

            // Show each subject only once. Subjects offered in the student's
            // own block appear first. Other block offerings remain selectable.
            // LEC and LAB are not displayed as separate subject entries.
            Console.WriteLine("\nAVAILABLE SUBJECTS (YOUR BLOCK FIRST, OTHER BLOCKS ALSO AVAILABLE)");
            for (int i = 0; i < availableSubjects.Count; i++)
            {
                Subject subject = availableSubjects[i];
                List<string> offeringSections = Schedules
                    .Where(schedule => schedule.SubjectCode.Equals(
                        subject.SubjectCode, StringComparison.OrdinalIgnoreCase))
                    .Where(schedule => Sections.Any(section =>
                        section.SectionCode.Equals(schedule.SectionCode,
                            StringComparison.OrdinalIgnoreCase)
                        && section.ProgramCode.Equals(student.ProgramCode,
                            StringComparison.OrdinalIgnoreCase)
                        && section.YearLevel == yearLevel))
                    .Select(schedule => schedule.SectionCode)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(sectionCode => sectionCode)
                    .ToList();

                bool offeredInOwnBlock = offeringSections.Contains(
                    student.SectionCode, StringComparer.OrdinalIgnoreCase);
                string blockLabel = offeredInOwnBlock
                    ? (offeringSections.Count > 1
                        ? "Your block + other blocks"
                        : "Your block")
                    : "Other blocks";

                Console.WriteLine($"{i + 1}. {subject.SubjectCode} - {subject.SubjectName} " +
                    $"({subject.Units} units) [{blockLabel}: {string.Join(", ", offeringSections)}]");
            }

            Console.Write("\nChoose a subject number (0 to cancel): ");
            if (!int.TryParse(Console.ReadLine(), out int subjectChoice)
                || subjectChoice < 1 || subjectChoice > availableSubjects.Count)
            {
                Console.WriteLine("Cancelled or invalid choice.");
                return;
            }

            Subject selectedSubject = availableSubjects[subjectChoice - 1];

            if (StudentLoads.Any(l =>
                l.StudentUsername.Equals(username, StringComparison.OrdinalIgnoreCase)
                && l.SubjectCode.Equals(selectedSubject.SubjectCode, StringComparison.OrdinalIgnoreCase)))
            {
                ShowError("You are already enrolled in this subject. Remove it first before changing sections.");
                return;
            }

            var sectionOptions = Schedules
                .Where(s => s.SubjectCode.Equals(selectedSubject.SubjectCode,
                    StringComparison.OrdinalIgnoreCase))
                .GroupBy(s => s.SectionCode, StringComparer.OrdinalIgnoreCase)
                .Select(g => new
                {
                    SectionCode = g.Key,
                    Classes = g.ToList()
                })
                .Where(g => Sections.Any(sec =>
                    sec.SectionCode.Equals(g.SectionCode, StringComparison.OrdinalIgnoreCase)
                    && sec.ProgramCode.Equals(student.ProgramCode, StringComparison.OrdinalIgnoreCase)
                    && sec.YearLevel == yearLevel))
                .OrderBy(g => g.SectionCode)
                .ToList();

            if (sectionOptions.Count == 0)
            {
                ShowError("No sections have schedules for this subject yet.");
                return;
            }

            Console.WriteLine("\nAVAILABLE SECTIONS (ONE SHARED LEC/LAB COUNTER PER SUBJECT)");
            for (int i = 0; i < sectionOptions.Count; i++)
            {
                var option = sectionOptions[i];
                int enrolled = GetSubjectSectionEnrollmentCount(
                    selectedSubject.SubjectCode, option.Classes);

                Console.WriteLine($"{i + 1}. {option.SectionCode} - {enrolled}/50");
            }

            Console.Write("\nChoose a section (0 to cancel): ");
            if (!int.TryParse(Console.ReadLine(), out int sectionChoice)
                || sectionChoice < 1 || sectionChoice > sectionOptions.Count)
            {
                Console.WriteLine("Cancelled or invalid choice.");
                return;
            }

            var selectedSection = sectionOptions[sectionChoice - 1];
            int currentEnrollment = GetSubjectSectionEnrollmentCount(
                selectedSubject.SubjectCode, selectedSection.Classes);

            if (currentEnrollment >= 50)
            {
                ShowError("This subject-section is full. Maximum capacity is 50 students.");
                return;
            }

            List<string> selectedIds = selectedSection.Classes
                .Select(s => s.ScheduleId).ToList();

            List<Schedule> alreadyChosen = StudentLoads
                .Where(l => l.StudentUsername.Equals(username, StringComparison.OrdinalIgnoreCase))
                .SelectMany(l => l.ScheduleId.Split('/'))
                .Select(id => Schedules.FirstOrDefault(s =>
                    s.ScheduleId.Equals(id, StringComparison.OrdinalIgnoreCase)))
                .Where(s => s != null).ToList();

            foreach (Schedule newClass in selectedSection.Classes)
            {
                if (alreadyChosen.Any(oldClass => newClass.Overlaps(oldClass)))
                {
                    ShowError("Schedule conflict detected. Choose another section.");
                    return;
                }
            }

            StudentLoads.Add(new StudentLoad(username,
                selectedSubject.SubjectCode, selectedSubject.Units,
                string.Join("/", selectedIds)));

            SaveStudentLoads();
            ShowSuccess("Subject successfully added to your schedule.");
        }

        // Removes one subject from a student's self-built schedule.
        public void RemoveStudentSubject(string username)
        {
            if (GetStudentEnrollmentMode(username) == "Block")
            {
                ShowError("You are in Block Section Mode. Switch to Non-Block Mode before removing individual subjects.");
                return;
            }

            List<StudentLoad> loads = StudentLoads
                .Where(l => l.StudentUsername.Equals(username, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (loads.Count == 0)
            {
                Console.WriteLine("You have no enrolled subjects.");
                return;
            }

            for (int i = 0; i < loads.Count; i++)
                Console.WriteLine($"{i + 1}. {loads[i].SubjectCode}");

            Console.Write("\nChoose a subject to remove (0 to cancel): ");
            if (!int.TryParse(Console.ReadLine(), out int choice)
                || choice < 1 || choice > loads.Count) return;

            StudentLoads.Remove(loads[choice - 1]);
            SaveStudentLoads();
            ShowSuccess("Subject removed from your schedule.");
        }

        public void GenerateStudentLoads(bool showMessage = true)
        {
            int generated = 0;

            foreach (User student in Users.Where(u => u.Role == "Student"))
            {
                // Students in year 2 and above build their own loads.
                if (GetStudentYearLevel(student) >= 2 && GetStudentYearLevel(student) <= 4)
                    continue;

                if (string.IsNullOrWhiteSpace(student.SectionCode))
                    continue;

                StudentLoads.RemoveAll(l =>
                    l.StudentUsername.Equals(student.Username,
                        StringComparison.OrdinalIgnoreCase));

                List<Schedule> studentSchedules = Schedules
                    .Where(s => s.SectionCode.Equals(
                        student.SectionCode,
                        StringComparison.OrdinalIgnoreCase))
                    .ToList();

                foreach (var group in studentSchedules.GroupBy(
                    s => s.SubjectCode.ToUpper()))
                {
                    Subject subject = Subjects.FirstOrDefault(s =>
                        s.SubjectCode.Equals(group.Key,
                            StringComparison.OrdinalIgnoreCase));

                    if (subject == null) continue;

                    string scheduleIds = string.Join("/",
                        group.Select(s => s.ScheduleId));

                    StudentLoads.Add(new StudentLoad(
                        student.Username,
                        subject.SubjectCode,
                        subject.Units,
                        scheduleIds));

                    generated++;
                }
            }

            SaveStudentLoads();

            if (showMessage)
            {
                ShowSuccess("\nStudent loads generated successfully.");
                Console.WriteLine("Total subject entries generated: " + generated);
            }
        }

        // shows the subjects and total units of a student
        public void DisplayStudentLoad(string username)
        {
            List<StudentLoad> loads = StudentLoads
                .Where(l => l.StudentUsername.Equals(username,
                    StringComparison.OrdinalIgnoreCase))
                .ToList();

            User student = Users.FirstOrDefault(u =>
                u.Username.Equals(username,
                    StringComparison.OrdinalIgnoreCase));

            if (student == null)
            {
                ShowError("Student not found.");
                return;
            }

            // the student's info is shown above the table
            Console.WriteLine("\nStudent: " + student.FullName);
            Console.WriteLine("Program: " + student.ProgramCode);
            if (GetStudentYearLevel(student) == 1)
                Console.WriteLine("Section: " + student.SectionCode);
            else
            {
                Console.WriteLine("Year Level: " + Ordinal(GetStudentYearLevel(student)) + " Year");
                Console.WriteLine("Assigned Block: " + student.SectionCode);
                Console.WriteLine("Enrollment Mode: " + GetStudentEnrollmentMode(username));
            }

            Section studentSection = Sections.FirstOrDefault(sec =>
                sec.SectionCode.Equals(student.SectionCode,
                    StringComparison.OrdinalIgnoreCase));

            if (studentSection != null && studentSection.YearLevel == 1)
            {
                Console.WriteLine("Year Level: " +
                    Ordinal(studentSection.YearLevel) + " Year");
            }

            if (loads.Count == 0)
            {
                Console.WriteLine(
                    "\nNo student load has been generated yet.");
                return;
            }

            Table table = MakeTable("STUDENT LOAD",
                "Code", "Subject", "Units", "Schedule");

            int totalUnits = 0;

            foreach (StudentLoad load in loads)
            {
                Subject subject = Subjects.FirstOrDefault(s =>
                    s.SubjectCode == load.SubjectCode);

                if (subject == null) continue;

                AddRow(table, subject.SubjectCode, subject.SubjectName,
                    load.Units.ToString(), load.ScheduleId);

                totalUnits += load.Units;
            }

            // the last row shows the total units (bold + green)
            table.AddRow("[bold]TOTAL[/]", "",
                "[bold green]" + totalUnits + "[/]", "");

            AnsiConsole.Write(table);
        }

        // shows only the classes of the teacher who logged in
        public void DisplayTeacherSchedule(string username)
        {
            Console.WriteLine();

            List<Schedule> teacherSchedules = Schedules
                .Where(s => s.TeacherUsername.Equals(username,
                    StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (teacherSchedules.Count == 0)
            {
                Console.WriteLine("No assigned classes yet.");
                return;
            }

            Table table = MakeTable("MY TEACHING SCHEDULE",
                "Subject", "Type", "Section", "Room", "Day", "Start", "End");

            foreach (Schedule schedule in teacherSchedules)
            {
                AddRow(table,
                    schedule.SubjectCode,
                    schedule.Type,
                    schedule.SectionCode,
                    schedule.Room,
                    schedule.Day,
                    FormatTime(schedule.StartTime),
                    FormatTime(schedule.EndTime));
            }

            AnsiConsole.Write(table);
        }

        // shows the schedule of the student's section
        public void DisplayStudentSchedule(string username)
        {
            User student = Users.FirstOrDefault(u =>
                u.Username.Equals(username,
                    StringComparison.OrdinalIgnoreCase));

            if (student == null) return;

            Console.WriteLine();

            List<string> enrolledScheduleIds = StudentLoads
                .Where(l => l.StudentUsername.Equals(username, StringComparison.OrdinalIgnoreCase))
                .SelectMany(l => l.ScheduleId.Split('/'))
                .ToList();

            List<Schedule> studentSchedules;
            if (GetStudentYearLevel(student) >= 2 && GetStudentYearLevel(student) <= 4)
            {
                studentSchedules = Schedules
                    .Where(s => enrolledScheduleIds.Contains(s.ScheduleId,
                        StringComparer.OrdinalIgnoreCase))
                    .ToList();
            }
            else
            {
                studentSchedules = Schedules
                    .Where(s => s.SectionCode.Equals(student.SectionCode,
                        StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            if (studentSchedules.Count == 0)
            {
                Console.WriteLine("No classes assigned yet.");
                return;
            }

            Table table = MakeTable("MY CLASS SCHEDULE",
                "Subject", "Type", "Section", "Room", "Day", "Start", "End");

            foreach (Schedule schedule in studentSchedules)
            {
                AddRow(table,
                    schedule.SubjectCode,
                    schedule.Type,
                    schedule.SectionCode,
                    schedule.Room,
                    schedule.Day,
                    FormatTime(schedule.StartTime),
                    FormatTime(schedule.EndTime));
            }

            AnsiConsole.Write(table);
        }

        // shows the students in the sections that the teacher handles
        public void DisplayClassList(string teacherUsername)
        {
            Console.WriteLine();

            // gets the sections of the teacher (no repeats)
            List<string> sectionCodes = Schedules
                .Where(s => s.TeacherUsername.Equals(
                    teacherUsername,
                    StringComparison.OrdinalIgnoreCase))
                .Select(s => s.SectionCode)
                .Distinct()
                .ToList();

            List<User> students = Users
                .Where(u => u.Role == "Student")
                .Where(u =>
                {
                    if (GetStudentYearLevel(u) == 1)
                        return sectionCodes.Contains(u.SectionCode,
                            StringComparer.OrdinalIgnoreCase);

                    List<string> enrolledIds = StudentLoads
                        .Where(l => l.StudentUsername.Equals(u.Username,
                            StringComparison.OrdinalIgnoreCase))
                        .SelectMany(l => l.ScheduleId.Split('/'))
                        .ToList();

                    return Schedules.Any(s =>
                        sectionCodes.Contains(s.SectionCode,
                            StringComparer.OrdinalIgnoreCase)
                        && enrolledIds.Contains(s.ScheduleId,
                            StringComparer.OrdinalIgnoreCase));
                })
                .ToList();

            if (students.Count == 0)
            {
                Console.WriteLine("No students found in your sections yet.");
                return;
            }

            Table table = MakeTable("MY STUDENTS",
                "Username", "Student Name", "Section");

            foreach (User student in students)
            {
                string studentSections;
                if (GetStudentYearLevel(student) == 1)
                {
                    studentSections = student.SectionCode;
                }
                else
                {
                    List<string> enrolledIds = StudentLoads
                        .Where(l => l.StudentUsername.Equals(student.Username,
                            StringComparison.OrdinalIgnoreCase))
                        .SelectMany(l => l.ScheduleId.Split('/'))
                        .ToList();

                    studentSections = string.Join(", ", Schedules
                        .Where(s => enrolledIds.Contains(s.ScheduleId,
                            StringComparer.OrdinalIgnoreCase))
                        .Select(s => s.SectionCode)
                        .Distinct(StringComparer.OrdinalIgnoreCase));
                }

                AddRow(table, student.Username, student.FullName,
                    studentSections);
            }

            AnsiConsole.Write(table);
        }
    }

    // this is where the program starts and where the menus are shown
    internal class Program
    {
        static CampusSyncManager manager = new CampusSyncManager();

        // if the user types this at a question, the task is cancelled
        const string CancelWord = "0";

        static void Main(string[] args)
        {
            // A fresh installation asks its owner to create the first Admin account.
            if (!manager.HasAdminAccount())
            {
                if (!CreateFirstAdminAccount())
                    return;
            }

            bool running = true;

            // keeps showing the main menu until the user picks exit
            while (running)
            {
                Console.Clear();
                ShowBanner();

                ShowMenu("MAIN MENU",
                    "1|Login",
                    "0|Exit");

                Console.Write("\nChoose an option: ");

                string choice = Console.ReadLine();

                if (choice == "1")
                {
                    Login();
                }
                else if (choice == "0")
                {
                    manager.SaveAllData();
                    running = false;
                    Console.WriteLine("Thank you for using CampusSync.");
                }
                else
                {
                    CampusSyncManager.ShowError("Invalid option.");
                    Pause();
                }
            }
        }

        // Collects the credentials for the first Admin account.
        // This replaces the old shared default username and password.
        static bool CreateFirstAdminAccount()
        {
            while (true)
            {
                Console.Clear();
                ShowBanner();
                Console.WriteLine("\n========== FIRST-TIME ADMIN SETUP ==========");
                Console.WriteLine("No Admin account exists yet.");
                Console.WriteLine("Create the account that will manage CampusSync.\n");

                Console.Write("Admin full name: ");
                string fullName = (Console.ReadLine() ?? "").Trim();

                Console.Write("Choose Admin username: ");
                string username = (Console.ReadLine() ?? "").Trim();

                Console.Write("Choose Admin password (at least 8 characters): ");
                string password = ReadPassword();

                Console.Write("Confirm Admin password: ");
                string confirmPassword = ReadPassword();

                if (string.IsNullOrWhiteSpace(fullName) ||
                    string.IsNullOrWhiteSpace(username))
                {
                    CampusSyncManager.ShowError(
                        "\nFull name and username cannot be empty.");
                    Pause();
                    continue;
                }

                if (password.Length < 8)
                {
                    CampusSyncManager.ShowError(
                        "\nPassword must contain at least 8 characters.");
                    Pause();
                    continue;
                }

                if (password != confirmPassword)
                {
                    CampusSyncManager.ShowError(
                        "\nThe passwords do not match. Please try again.");
                    Pause();
                    continue;
                }

                if (manager.CreateInitialAdminAccount(
                    username, password, fullName))
                {
                    CampusSyncManager.ShowSuccess(
                        "\nAdmin account created successfully.");
                    Pause();
                    return true;
                }

                CampusSyncManager.ShowError(
                    "\nThat username is already in use or an Admin account already exists.");
                Pause();
            }
        }

        // ===== DISPLAY HELPERS (NEW) =====

        // shows the program name inside a box
        static void ShowBanner()
        {
            Panel panel = new Panel(
                "[bold]CAMPUS_SYNC[/]\nAcademic Scheduling and Student Load");
            panel.Border = BoxBorder.Double;
            panel.BorderColor(Spectre.Console.Color.Blue);
            AnsiConsole.Write(panel);
        }

        // shows a menu as a table
        // each option is written as "number|text", like "1|Login"
        static void ShowMenu(string title, params string[] options)
        {
            Table table = CampusSyncManager.MakeTable(title, "No.", "Option");

            foreach (string option in options)
            {
                string[] parts = option.Split('|');
                CampusSyncManager.AddRow(table, parts[0], parts[1]);
            }

            AnsiConsole.Write(table);
        }

        // handles the login and checks the account
        // the user can try as many times as needed
        // (type 0 as the username to go back to the main menu)
        static void Login()
        {
            while (true)
            {
                Console.Clear();
                ShowBanner();
                Console.WriteLine("\n========== LOGIN ==========");
                Console.WriteLine("Enter the username or student ID assigned to your account.");
                Console.WriteLine("(Tip: type " + CancelWord +
                    " as the username to go back)\n");

                Console.Write("Username / ID Number: ");
                string username = Console.ReadLine();

                if (username != null && username.Trim() == CancelWord)
                    return;

                Console.Write("Password: ");
                string password = ReadPassword();

                User loggedInUser = manager.Users.FirstOrDefault(u =>
                    u.CheckLogin(username, password));

                if (loggedInUser != null)
                {
                    CampusSyncManager.ShowSuccess(
                        "\nWelcome, " + loggedInUser.FullName + "!");
                    Pause();

                    // opens the menu based on the role of the account
                    if (loggedInUser.Role == "Admin")
                        AdminMenu();
                    else if (loggedInUser.Role == "Teacher")
                        TeacherMenu(loggedInUser);
                    else if (loggedInUser.Role == "Student")
                        StudentMenu(loggedInUser);

                    return;
                }

                CampusSyncManager.ShowError("\nInvalid username or password.");
                Pause();
            }
        }

        // menu for the admin only
        static void AdminMenu()
        {
            bool loggedIn = true;

            while (loggedIn)
            {
                Console.Clear();

                // shows what is already done and what to do next
                ShowSetupChecklist();

                ShowMenu("ADMIN DASHBOARD",
                    "1|Create Teacher Account",
                    "2|Create Student Account",
                    "3|View All Accounts",
                    "4|Delete Account",
                    "5|View Academic Programs",
                    "6|Add Subject",
                    "7|View Subjects",
                    "8|Add Section",
                    "9|View Sections",
                    "10|Add Class Schedule",
                    "11|View All Schedules",
                    "12|Generate Student Loads",
                    "13|View Student Load",
                    "0|Logout");

                Console.Write("\nChoose an option: ");
                string choice = Console.ReadLine();

                switch (choice)
                {
                    case "1":
                        CreateTeacher();
                        break;

                    case "2":
                        CreateStudent();
                        break;

                    case "3":
                        manager.DisplayAccounts();
                        break;

                    case "4":
                        DeleteAccount();
                        break;

                    case "5":
                        manager.DisplayPrograms();
                        break;

                    case "6":
                        AddSubject();
                        break;

                    case "7":
                        manager.DisplaySubjects();
                        break;

                    case "8":
                        AddSection();
                        break;

                    case "9":
                        manager.DisplaySections();
                        break;

                    case "10":
                        AddSchedule();
                        break;

                    case "11":
                        manager.DisplaySchedules();
                        break;

                    case "12":
                        GenerateLoads();
                        break;

                    case "13":
                        ViewStudentLoad();
                        break;

                    case "0":
                        loggedIn = false;
                        break;

                    default:
                        CampusSyncManager.ShowError("Invalid option.");
                        break;
                }

                if (loggedIn) Pause();
            }
        }

        // shows the steps the admin should follow in order as a table
        // DONE means finished, TODO means not done yet
        static void ShowSetupChecklist()
        {
            int subjectCount = manager.Subjects.Count;
            int sectionCount = manager.Sections.Count;
            int teacherCount = manager.Users.Count(u => u.Role == "Teacher");
            int studentCount = manager.Users.Count(u => u.Role == "Student");
            int scheduleCount = manager.Schedules.Count;

            Table table = CampusSyncManager.MakeTable(
                "SETUP CHECKLIST (do the steps in order)",
                "Status", "Step", "Option", "Count", "Note");

            // these rows are written directly because the Mark method
            // gives colored text
            table.AddRow(Mark(subjectCount > 0), "1. Add subjects",
                "6", subjectCount.ToString(), "");
            table.AddRow(Mark(sectionCount > 0), "2. Add sections",
                "8", sectionCount.ToString(), "");
            table.AddRow(Mark(teacherCount > 0), "3. Create teachers",
                "1", teacherCount.ToString(), "");
            table.AddRow(Mark(studentCount > 0), "4. Create students",
                "2", studentCount.ToString(), "needs a section");
            table.AddRow(Mark(scheduleCount > 0), "5. Add class schedules",
                "10", scheduleCount.ToString(),
                "needs subject, section, teacher");

            AnsiConsole.Write(table);
            Console.WriteLine("Student loads update on their own after step 5.\n");
        }

        // gives a green DONE if done and a red TODO if not done
        static string Mark(bool done)
        {
            if (done)
                return "[green]DONE[/]";
            else
                return "[red]TODO[/]";
        }

        // asks the admin for the details of the new teacher
        // the username is made automatically (T001, T002, ...)
        static void CreateTeacher()
        {
            Console.WriteLine("\n========== CREATE TEACHER ==========");
            ShowCancelHint();

            string name = AskText("Full Name: ");
            if (name == null) { ShowCancelled(); return; }

            string username = manager.GenerateTeacherUsername();
            Console.WriteLine("Username (automatic): " + username);

            string password = AskText("Password: ");
            if (password == null) { ShowCancelled(); return; }

            if (manager.CreateAccount(username, password, name,
                "Teacher", "", ""))
            {
                Console.WriteLine("The teacher logs in with the username: " +
                    username);
            }
        }

        // asks the admin for the student's details and section
        // the ID number is made automatically from the year level (like 2026-0001)
        // and it is also the username of the student
        static void CreateStudent()
        {
            Console.WriteLine("\n========== CREATE STUDENT ==========");

            // a student needs a section, so check this first
            if (manager.Sections.Count == 0)
            {
                CampusSyncManager.ShowError(
                    "You can't create a student yet. Add a section first (option 8).");
                return;
            }

            ShowCancelHint();

            string name = AskText("Full Name: ");
            if (name == null) { ShowCancelled(); return; }

            string password = AskText("Password: ");
            if (password == null) { ShowCancelled(); return; }

            manager.DisplaySections();
            Console.WriteLine();

            Section section = AskSection(manager.Sections);
            if (section == null) { ShowCancelled(); return; }

            // the program is taken from the section so the admin
            // can't pick a program that doesn't match
            Console.WriteLine("Program: " + section.ProgramCode);
            Console.WriteLine("Year Level: " +
                CampusSyncManager.Ordinal(section.YearLevel) + " year (batch " +
                manager.GetBatchYear(section.YearLevel) + ")");

            // the ID number is made from the year level of the section
            string studentId = manager.GenerateStudentId(section.YearLevel);
            Console.WriteLine("ID Number (automatic): " + studentId);

            if (manager.CreateAccount(studentId, password, name,
                "Student", section.ProgramCode, section.SectionCode))
            {
                Console.WriteLine("The student logs in with the ID number: " +
                    studentId);
            }
        }


        // lets the admin pick an account and delete it
        static void DeleteAccount()
        {
            Console.WriteLine("\n========== DELETE ACCOUNT ==========");

            // the admin can't be deleted so check if there is anyone else
            if (!manager.Users.Any(u => u.Role != "Admin"))
            {
                CampusSyncManager.ShowError(
                    "There are no teacher or student accounts to delete.");
                return;
            }

            ShowCancelHint();
            manager.DisplayAccounts();
            Console.WriteLine();

            User account = AskUser("Enter username / ID number to delete: ", "");
            if (account == null) { ShowCancelled(); return; }

            Console.WriteLine("\nAccount Details:");
            Console.WriteLine("Name: " + account.FullName);
            Console.WriteLine("Username: " + account.Username);
            Console.WriteLine("Role: " + account.Role);

            // asks again first so it doesn't get deleted by accident
            Console.Write("\nAre you sure you want to delete this account? (Y/N): ");
            string confirmation = Console.ReadLine();

            if (!string.Equals(confirmation?.Trim(), "Y",
                StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine("Deletion cancelled.");
                return;
            }

            manager.DeleteAccount(account.Username);
        }

        // asks the admin for the details of the new subject
        static void AddSubject()
        {
            Console.WriteLine("\n========== ADD SUBJECT ==========");
            ShowCancelHint();

            manager.DisplayPrograms();
            Console.WriteLine();

            string code = AskNewSubjectCode();
            if (code == null) { ShowCancelled(); return; }

            string name = AskText("Subject Name: ");
            if (name == null) { ShowCancelled(); return; }

            Console.WriteLine("\nSubject type: 1 = Lecture only, 2 = Lab only, 3 = Lecture and Lab");
            int type = AskNumber("Subject type (1-3): ", 1, 3);
            if (type == -1) { ShowCancelled(); return; }

            int lecHours = 0, lecUnits = 0, labHours = 0, labUnits = 0;

            // asks for the lecture hours and units (if the subject has a lecture)
            if (type == 1 || type == 3)
            {
                lecHours = AskNumber("Lecture Hours per week (1-6): ", 1, 6);
                if (lecHours == -1) { ShowCancelled(); return; }

                lecUnits = AskNumber("Lecture Units (1-6): ", 1, 6);
                if (lecUnits == -1) { ShowCancelled(); return; }
            }

            // asks for the lab hours and units (if the subject has a lab)
            if (type == 2 || type == 3)
            {
                labHours = AskNumber("Lab Hours per week (1-6): ", 1, 6);
                if (labHours == -1) { ShowCancelled(); return; }

                labUnits = AskNumber("Lab Units (1-6): ", 1, 6);
                if (labUnits == -1) { ShowCancelled(); return; }
            }

            string programCode = AskExistingProgram();
            if (programCode == null) { ShowCancelled(); return; }

            // year-level choices depend on the selected academic program
            int yearLevel = AskNumber("Year Level of the subject (1-4): ", 1, 4);
            if (yearLevel == -1) { ShowCancelled(); return; }

            int semester = AskNumber("Semester of the subject (1-2): ", 1, 2);
            if (semester == -1) { ShowCancelled(); return; }

            manager.AddSubject(code, name, lecHours, labHours,
                lecUnits, labUnits, programCode, yearLevel, semester);
        }

        // asks the admin for the details of the new section
        static void AddSection()
        {
            Console.WriteLine("\n========== ADD SECTION ==========");
            ShowCancelHint();

            manager.DisplayPrograms();
            Console.WriteLine("\nSection code guide (use the program prefix followed by a number):");

            foreach (AcademicProgram program in manager.Programs)
            {
                Console.WriteLine("  " + program.Code + " = " +
                    manager.GetSectionPrefix(program.Code));
            }

            Console.WriteLine();

            string programCode = AskExistingProgram();
            if (programCode == null) { ShowCancelled(); return; }

            // keeps asking for the section code until it is valid
            string code;

            while (true)
            {
                code = AskText("Section Code: ");
                if (code == null) { ShowCancelled(); return; }

                if (manager.IsValidSectionCode(code, programCode))
                    break;
            }

            int yearLevel = AskNumber("Year Level (1-4): ", 1, 4);
            if (yearLevel == -1) { ShowCancelled(); return; }

            manager.AddSection(code, programCode, yearLevel);
        }

        // asks for the schedule details then sends them to the manager to check
        // every subject has a lecture and a lab, on the 2 days of the chosen pattern
        static void AddSchedule()
        {
            Console.WriteLine("\n========== ADD CLASS SCHEDULE ==========");

            // a schedule needs a subject, a section, and a teacher
            bool hasTeacher = manager.Users.Any(u => u.Role == "Teacher");

            if (manager.Subjects.Count == 0 ||
                manager.Sections.Count == 0 || !hasTeacher)
            {
                CampusSyncManager.ShowError(
                    "You can't add a schedule yet. Please add these first:");

                if (manager.Subjects.Count == 0)
                    Console.WriteLine("- at least 1 subject (option 6)");

                if (manager.Sections.Count == 0)
                    Console.WriteLine("- at least 1 section (option 8)");

                if (!hasTeacher)
                    Console.WriteLine("- at least 1 teacher account (option 1)");

                return;
            }

            ShowCancelHint();

            manager.DisplaySubjects();
            Console.WriteLine();

            Subject subject = AskExistingSubject();
            if (subject == null) { ShowCancelled(); return; }

            // only the sections of the same program and year level
            // as the subject are shown
            List<Section> matchingSections = manager.Sections
                .Where(s => s.ProgramCode == subject.ProgramCode &&
                    s.YearLevel == subject.YearLevel)
                .ToList();

            string subjectTerm = subject.ProgramCode + " " +
                CampusSyncManager.Ordinal(subject.YearLevel) + " year";

            if (matchingSections.Count == 0)
            {
                CampusSyncManager.ShowError("There is no " + subjectTerm +
                    " section yet. Add one first (option 8).");
                return;
            }

            // the matching sections are shown in a table
            Table sectionTable = CampusSyncManager.MakeTable(
                "SECTIONS FOR " + subjectTerm.ToUpper(),
                "Section", "Year Level");

            foreach (Section section in matchingSections)
            {
                CampusSyncManager.AddRow(sectionTable, section.SectionCode,
                    CampusSyncManager.Ordinal(section.YearLevel));
            }

            Console.WriteLine();
            AnsiConsole.Write(sectionTable);
            Console.WriteLine();

            Section chosenSection = AskSection(matchingSections);
            if (chosenSection == null) { ShowCancelled(); return; }

            // a subject only gets one lec + lab schedule for each section
            if (manager.HasSchedule(subject.SubjectCode, chosenSection.SectionCode))
            {
                CampusSyncManager.ShowError(subject.SubjectCode +
                    " already has a schedule for section " +
                    chosenSection.SectionCode + ".");
                return;
            }

            // the teachers are shown in a table
            Table teacherTable = CampusSyncManager.MakeTable(
                "AVAILABLE TEACHERS", "Username", "Full Name");

            foreach (User teacher in manager.Users.Where(u =>
                u.Role == "Teacher"))
            {
                CampusSyncManager.AddRow(teacherTable,
                    teacher.Username, teacher.FullName);
            }

            Console.WriteLine();
            AnsiConsole.Write(teacherTable);

            // the 3 day patterns are shown in a table
            Table patternTable = CampusSyncManager.MakeTable(
                "DAY PATTERNS", "No.", "Pattern", "Lecture Day", "Lab Day");

            for (int i = 0; i < CampusSyncManager.DayPatterns.Length; i++)
            {
                string[] patternDays =
                    manager.GetPatternDays(CampusSyncManager.DayPatterns[i]);

                CampusSyncManager.AddRow(patternTable,
                    (i + 1).ToString(), CampusSyncManager.DayPatterns[i],
                    patternDays[0], patternDays[1]);
            }

            Console.WriteLine();
            AnsiConsole.Write(patternTable);
            Console.WriteLine();

            int patternChoice = AskNumber("Day pattern (1-3): ", 1, 3);
            if (patternChoice == -1) { ShowCancelled(); return; }

            string pattern = CampusSyncManager.DayPatterns[patternChoice - 1];
            string[] days = manager.GetPatternDays(pattern);

            Console.WriteLine();

            // shows what this subject has (the hours come from the subject)
            Console.WriteLine(subject.SubjectCode + " has: " +
                (subject.LecHours > 0
                    ? "Lecture " + subject.LecHours + " hrs (" + days[0] + ")  "
                    : "") +
                (subject.LabHours > 0
                    ? "Lab " + subject.LabHours + " hrs (" + days[1] + ")"
                    : ""));
            Console.WriteLine("The end time is set automatically from the hours.\n");

            // this loop is here so if there is a conflict, the admin only
            // has to change the teacher, room, or time (not everything again)
            while (true)
            {
                User chosenTeacher = AskUser("Teacher Username: ", "Teacher");
                if (chosenTeacher == null) { ShowCancelled(); return; }

                string lecRoom = null;
                string labRoom = null;
                TimeSpan lecStart = TimeSpan.Zero;
                TimeSpan labStart = TimeSpan.Zero;

                // only asks for the lecture if the subject has lecture hours
                if (subject.LecHours > 0)
                {
                    Console.WriteLine("\n--- LECTURE (" + days[0] + ") ---");

                    lecRoom = AskText("Lecture Room: ");
                    if (lecRoom == null) { ShowCancelled(); return; }

                    if (!AskTime("Lecture Start Time (example 9:00 AM or 1:30 PM): ",
                        out lecStart))
                    {
                        ShowCancelled();
                        return;
                    }
                }

                // only asks for the lab if the subject has lab hours
                if (subject.LabHours > 0)
                {
                    Console.WriteLine("\n--- LAB (" + days[1] + ") ---");

                    labRoom = AskText("Lab Room: ");
                    if (labRoom == null) { ShowCancelled(); return; }

                    if (!AskTime("Lab Start Time (example 9:00 AM or 1:30 PM): ",
                        out labStart))
                    {
                        ShowCancelled();
                        return;
                    }
                }

                bool added = manager.AddSchedule(subject.SubjectCode,
                    chosenSection.SectionCode, chosenTeacher.Username,
                    pattern, lecRoom, lecStart, labRoom, labStart);

                if (added)
                    return;

                // the schedule had a conflict, so ask if they want to retry
                Console.Write(
                    "\nDo you want to try a different teacher, room, or time? (Y/N): ");
                string answer = Console.ReadLine();

                if (!string.Equals(answer?.Trim(), "Y",
                    StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                Console.WriteLine();
            }
        }

        // checks first if there is something to generate
        static void GenerateLoads()
        {
            bool hasStudents = manager.Users.Any(u => u.Role == "Student");

            if (!hasStudents || manager.Schedules.Count == 0)
            {
                CampusSyncManager.ShowError("Nothing to generate yet.");

                if (!hasStudents)
                    Console.WriteLine("- Create at least 1 student first (option 2).");

                if (manager.Schedules.Count == 0)
                    Console.WriteLine("- Add at least 1 class schedule first (option 10).");

                return;
            }

            manager.GenerateStudentLoads();
        }

        // shows the list of students then asks which one to view
        static void ViewStudentLoad()
        {
            List<User> students = manager.Users
                .Where(u => u.Role == "Student")
                .ToList();

            if (students.Count == 0)
            {
                CampusSyncManager.ShowError(
                    "There are no students yet. Create one first (option 2).");
                return;
            }

            // the students are shown in a table
            Table table = CampusSyncManager.MakeTable("STUDENTS",
                "ID Number", "Full Name", "Section");

            foreach (User student in students)
            {
                CampusSyncManager.AddRow(table, student.Username,
                    student.FullName, student.SectionCode);
            }

            Console.WriteLine();
            AnsiConsole.Write(table);

            Console.WriteLine();
            ShowCancelHint();

            User chosen = AskUser("Enter student ID number: ", "Student");
            if (chosen == null) { ShowCancelled(); return; }

            manager.DisplayStudentLoad(chosen.Username);
        }

        // menu for teachers to see their classes
        static void TeacherMenu(User teacher)
        {
            bool loggedIn = true;

            while (loggedIn)
            {
                Console.Clear();
                Console.WriteLine("Welcome, " + teacher.FullName + "\n");

                ShowMenu("TEACHER DASHBOARD",
                    "1|View My Teaching Schedule",
                    "2|View My Student Lists",
                    "3|View All Subjects",
                    "0|Logout");

                Console.Write("\nChoose an option: ");
                string choice = Console.ReadLine();

                switch (choice)
                {
                    case "1":
                        manager.DisplayTeacherSchedule(teacher.Username);
                        break;

                    case "2":
                        manager.DisplayClassList(teacher.Username);
                        break;

                    case "3":
                        manager.DisplaySubjects();
                        break;

                    case "0":
                        loggedIn = false;
                        break;

                    default:
                        CampusSyncManager.ShowError("Invalid option.");
                        break;
                }

                if (loggedIn) Pause();
            }
        }

        // menu for students to see their own load and schedule
        static void StudentMenu(User student)
        {
            bool loggedIn = true;

            while (loggedIn)
            {
                Console.Clear();
                Console.WriteLine("Welcome, " + student.FullName + "\n");

                int studentYear = manager.GetStudentYearLevel(student);

                if (studentYear >= 2 && studentYear <= 4)
                {
                    Console.WriteLine("Assigned Block: " + student.SectionCode);
                    Console.WriteLine("Enrollment Mode: " + manager.GetStudentEnrollmentMode(student.Username) + "\n");
                    if (manager.GetStudentEnrollmentMode(student.Username) == "Block")
                    {
                        ShowMenu("STUDENT DASHBOARD",
                            "1|View My Student Load",
                            "2|View My Class Schedule",
                            "5|Change Enrollment Mode",
                            "0|Logout");
                    }
                    else
                    {
                        ShowMenu("STUDENT DASHBOARD",
                            "1|View My Student Load",
                            "2|View My Class Schedule",
                            "3|Update My Schedule",
                            "4|Remove a Subject",
                            "5|Change Enrollment Type",
                            "0|Logout");
                    }
                }
                else
                {
                    ShowMenu("STUDENT DASHBOARD",
                        "1|View My Student Load",
                        "2|View My Class Schedule",
                        "0|Logout");
                }

                Console.Write("\nChoose an option: ");
                string choice = Console.ReadLine();

                switch (choice)
                {
                    case "1":
                        manager.DisplayStudentLoad(student.Username);
                        break;

                    case "2":
                        manager.DisplayStudentSchedule(student.Username);
                        break;

                    case "3":
                        if (manager.GetStudentYearLevel(student) >= 2 && manager.GetStudentYearLevel(student) <= 4)
                            manager.BuildStudentSchedule(student.Username);
                        else
                            CampusSyncManager.ShowError("This option is only for 2nd year students and above.");
                        break;

                    case "4":
                        if (manager.GetStudentYearLevel(student) >= 2 && manager.GetStudentYearLevel(student) <= 4)
                            manager.RemoveStudentSubject(student.Username);
                        else
                            CampusSyncManager.ShowError("This option is only for 2nd year students and above.");
                        break;

                    case "5":
                        if (manager.GetStudentYearLevel(student) >= 2 && manager.GetStudentYearLevel(student) <= 4)
                            manager.ChangeStudentEnrollmentMode(student.Username);
                        else
                            CampusSyncManager.ShowError("Enrollment mode selection is only for 2nd year students and above.");
                        break;

                    case "0":
                        loggedIn = false;
                        break;

                    default:
                        CampusSyncManager.ShowError("Invalid option.");
                        break;
                }

                if (loggedIn) Pause();
            }
        }

        // ===== INPUT HELPERS =====
        // these keep asking the same question until the answer is valid,
        // so the user only retypes the wrong answer (not the whole form)
        // if the user types 0, they return null (or -1 / false) which means cancel

        // reminds the user that they can cancel
        static void ShowCancelHint()
        {
            Console.WriteLine("(Tip: type " + CancelWord +
                " at any question to cancel)\n");
        }

        // message when the user cancels
        static void ShowCancelled()
        {
            Console.WriteLine("\nCancelled. Nothing was saved.");
        }

        // asks for text and doesn't accept an empty answer
        static string AskText(string prompt)
        {
            while (true)
            {
                Console.Write(prompt);
                string value = Console.ReadLine();

                if (value != null && value.Trim() == CancelWord)
                    return null;

                if (!string.IsNullOrWhiteSpace(value))
                    return value.Trim();

                CampusSyncManager.ShowError("Input cannot be empty.");
            }
        }

        // asks for a whole number between min and max
        // returns -1 if the user cancels
        static int AskNumber(string prompt, int min, int max)
        {
            while (true)
            {
                Console.Write(prompt);
                string input = Console.ReadLine();

                if (input != null && input.Trim() == CancelWord)
                    return -1;

                if (int.TryParse(input, out int number) &&
                    number >= min && number <= max)
                {
                    return number;
                }

                CampusSyncManager.ShowError("Enter a number from " +
                    min + " to " + max + ".");
            }
        }

        // asks for a username that is not used yet
        static string AskNewUsername()
        {
            while (true)
            {
                string username = AskText("Username: ");

                if (username == null)
                    return null;

                bool taken = manager.Users.Any(u =>
                    u.Username.Equals(username,
                        StringComparison.OrdinalIgnoreCase));

                if (!taken)
                    return username;

                CampusSyncManager.ShowError(
                    "That username is already taken. Try another one.");
            }
        }

        // asks for a subject code that is not used yet
        static string AskNewSubjectCode()
        {
            while (true)
            {
                string code = AskText("Subject Code: ");

                if (code == null)
                    return null;

                bool taken = manager.Subjects.Any(s =>
                    s.SubjectCode.Equals(code,
                        StringComparison.OrdinalIgnoreCase));

                if (!taken)
                    return code;

                CampusSyncManager.ShowError(
                    "That subject code already exists. Try another one.");
            }
        }

        // asks for a program code that really exists
        static string AskExistingProgram()
        {
            while (true)
            {
                string code = AskText("Program Code: ");

                if (code == null)
                    return null;

                AcademicProgram program = manager.Programs.FirstOrDefault(p =>
                    p.Code.Equals(code, StringComparison.OrdinalIgnoreCase));

                if (program != null)
                    return program.Code;

                CampusSyncManager.ShowError(
                    "Program not found. Choose from the list above.");
            }
        }

        // asks for a subject code that really exists
        static Subject AskExistingSubject()
        {
            while (true)
            {
                string code = AskText("Subject Code: ");

                if (code == null)
                    return null;

                Subject subject = manager.Subjects.FirstOrDefault(s =>
                    s.SubjectCode.Equals(code,
                        StringComparison.OrdinalIgnoreCase));

                if (subject != null)
                    return subject;

                CampusSyncManager.ShowError(
                    "Subject not found. Check the list above and try again.");
            }
        }

        // asks for a section code, but only accepts one from the given list
        static Section AskSection(List<Section> choices)
        {
            while (true)
            {
                string code = AskText("Section Code: ");

                if (code == null)
                    return null;

                Section section = choices.FirstOrDefault(s =>
                    s.SectionCode.Equals(code,
                        StringComparison.OrdinalIgnoreCase));

                if (section != null)
                    return section;

                CampusSyncManager.ShowError(
                    "Section not found. Choose from the list above.");
            }
        }

        // asks for the username of an existing account
        // role can be "Teacher", "Student", or "" (any role)
        static User AskUser(string prompt, string role)
        {
            while (true)
            {
                string username = AskText(prompt);

                if (username == null)
                    return null;

                User user = manager.Users.FirstOrDefault(u =>
                    u.Username.Equals(username,
                        StringComparison.OrdinalIgnoreCase)
                    && (role == "" || u.Role == role));

                if (user != null)
                    return user;

                CampusSyncManager.ShowError(
                    "Username not found. Check the list above and try again.");
            }
        }

        // asks for a day and saves it in a proper format
        // (example: "monday" becomes "Monday")
        static string AskDay()
        {
            List<string> validDays = new List<string>
            {
                "Monday", "Tuesday", "Wednesday",
                "Thursday", "Friday", "Saturday"
            };

            while (true)
            {
                string entered = AskText("Day (Monday-Saturday): ");

                if (entered == null)
                    return null;

                string day = validDays.FirstOrDefault(d =>
                    d.Equals(entered, StringComparison.OrdinalIgnoreCase));

                if (day != null)
                    return day;

                CampusSyncManager.ShowError(
                    "Invalid day. Choose from Monday to Saturday.");
            }
        }

        // asks for a time like 9:00 AM or 1:30 PM
        // returns false if the user cancels
        static bool AskTime(string prompt, out TimeSpan time)
        {
            while (true)
            {
                Console.Write(prompt);
                string input = Console.ReadLine();

                if (input == null)
                    input = "";

                input = input.Trim();

                if (input == CancelWord)
                {
                    time = TimeSpan.Zero;
                    return false;
                }

                if (CampusSyncManager.TryParseTime(input, out time))
                    return true;

                CampusSyncManager.ShowError(
                    "Invalid time. Use the format 9:00 AM or 1:30 PM.");
            }
        }

        // reads a password and shows * for every letter typed
        // (Backspace erases the last letter, Enter finishes)
        static string ReadPassword()
        {
            string password = "";

            while (true)
            {
                ConsoleKeyInfo key = Console.ReadKey(true);

                if (key.Key == ConsoleKey.Enter)
                {
                    Console.WriteLine();
                    return password;
                }

                if (key.Key == ConsoleKey.Backspace)
                {
                    if (password.Length > 0)
                    {
                        password = password.Substring(0, password.Length - 1);
                        Console.Write("\b \b");
                    }
                }
                else if (!char.IsControl(key.KeyChar))
                {
                    password += key.KeyChar;
                    Console.Write("*");
                }
            }
        }

        // pauses the screen so the user can read what is shown
        static void Pause()
        {
            Console.WriteLine("\nPress any key to continue...");
            Console.ReadKey();
        }
    }
}
