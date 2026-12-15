using System.Text;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Domain.Enums;
using static OgrenciDanismanlik.Infrastructure.Obis.Fake.FakeCoursePlan;

namespace OgrenciDanismanlik.Infrastructure.Obis.Fake;

/// <summary>
/// Bilgi İşlem erişimi gelene kadar gerçekçi SAHTE OBİS verisi üretir (gerçek kişi verisi içermez).
/// Sabit tohum değeri sayesinde aynı gün için her çalıştırmada aynı veri üretilir.
/// Notlar içeride bir ders planıyla simüle edilir; dışarı yalnızca toplamlar (GANO, dönem ortalaması, AKTS) verilir.
/// Ders listesi ve ders notları kapsam dışıdır (5.9). Uyarı ekranında görünsün diye düşük ortalamalı öğrenciler de üretilir.
/// </summary>
public sealed class FakeObisDataSource(IAppClock clock, IOptionsMonitor<ObisOptions> options) : IObisDataSource
{
    public const string DepartmentCode = "331100";            // Bilgisayar Mühendisliği (6 haneli OBİS bölüm kodu)
    public const string StaffEmailDomain = "selcuk.edu.tr";
    public const string StudentEmailDomain = "ogr.selcuk.edu.tr";
    public const string FixedAdvisorStaffCode = "P1001";      // Dr. Öğr. Üyesi Ayşe Kaya (tasarımlardaki danışman)
    public const string HeadStaffCode = "P1002";              // Bölüm başkanı (Prof. Dr.)
    public const string FixedStudentNumber = "220201034";     // Mehmet Yılmaz (tasarımlardaki öğrenci)

    private const int Seed = 20261117;
    private const int StudentsPerClass = 42;
    /// <summary>Eski devamsızlık simülasyonunun sınırı; yalnızca rastgele sayı sırası (ve böylece tüm notlar) değişmesin diye.</summary>
    private const int AbsenceLimit = 4;

    /// <summary>1. sınıfın son bu kadar öğrencisine OBİS'te danışman atanmamıştır (Senaryo 5: yeni kayıtlar).</summary>
    public const int UnassignedNewStudents = 6;

    private static readonly (string Letter, decimal Points, double MinScore)[] GradeScale =
    [
        ("AA", 4.0m, 0.88), ("BA", 3.5m, 0.78), ("BB", 3.0m, 0.68), ("CB", 2.5m, 0.58), ("CC", 2.0m, 0.48),
        ("DC", 1.5m, 0.40), ("DD", 1.0m, 0.33), ("FD", 0.5m, 0.26), ("FF", 0.0m, double.MinValue)
    ];

    public Task<ObisSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        // Yalnızca geliştirme/deneme: kaynağa ulaşılamamış gibi davran (Obis:Fake:FailWith)
        if (options.CurrentValue.Fake.FailWith is { Length: > 0 } message)
        {
            throw new InvalidOperationException(message);
        }
        return Task.FromResult(Generate(clock.Today));
    }

    public static ObisSnapshot Generate(DateOnly today)
    {
        var random = new FakeRandom(Seed);
        var currentStartYear = today.Month >= 9 ? today.Year : today.Year - 1;

        var terms = BuildTerms(currentStartYear, today);
        var advisors = BuildAdvisors(random);

        var students = new List<ObisStudent>();
        var termResults = new List<ObisTermResult>();
        var assignments = new List<ObisAdvisorAssignment>();
        var archivedCount = 0;

        foreach (var profile in BuildStudentProfiles(random, currentStartYear))
        {
            var history = SimulateHistory(profile, terms, today, random);
            students.Add(history.Student);
            termResults.AddRange(history.TermResults);

            // Mezunların ve okuldan ayrılanların aktif danışmanı olmaz; son danışmanları kapalı dönem olarak gelir
            // (Arşiv, Salı revizyonu madde 2). İlk ikisi demo danışmanın (advisors[0]) eski öğrencisidir.
            if (!HasAdvisor(history.Student.Status))
            {
                var lastAdvisor = archivedCount++ < DemoAdvisorArchivedStudents
                    ? advisors[0]
                    : advisors[(profile.Sequence + profile.EntryYear) % advisors.Count];
                var leftOn = history.Student.Status == StudentStatus.Graduated
                    ? new DateOnly(currentStartYear, 7, 1)
                    : Min(today, new DateOnly(currentStartYear, 9, 30));
                assignments.Add(new ObisAdvisorAssignment(profile.Number, lastAdvisor.StaffCode, history.Student.EnrolledOn, leftOn));
                continue;
            }
            if (IsUnassignedNewStudent(profile, currentStartYear))
            {
                continue;
            }
            var advisor = profile.Number == FixedStudentNumber
                ? advisors[0]
                : advisors[(profile.Sequence + profile.EntryYear) % advisors.Count];
            assignments.Add(new ObisAdvisorAssignment(profile.Number, advisor.StaffCode, history.Student.EnrolledOn));
        }

        return new ObisSnapshot(
            [new ObisDepartment(DepartmentCode, "Bilgisayar Mühendisliği", "Teknoloji Fakültesi", HeadStaffCode)],
            advisors, students, terms.Select(t => t.Term).ToList(), termResults, assignments);
    }

    /// <summary>Arşiv ekranında demo danışmanın (Ayşe Kaya) kaç eski öğrencisi olsun.</summary>
    private const int DemoAdvisorArchivedStudents = 2;

    private static DateOnly Min(DateOnly a, DateOnly b) => a < b ? a : b;

    /// <summary>Mezun, kaydı silinmiş ve yatay geçişle ayrılmış öğrencinin aktif danışmanı olmaz (son danışmanı kapalı dönemdir).</summary>
    public static bool HasAdvisor(StudentStatus status) =>
        status is not (StudentStatus.Graduated or StudentStatus.Withdrawn or StudentStatus.TransferredOut);

    /// <summary>
    /// Ekranlarda her durumdan örnek olsun diye seçilmiş öğrenciler: (sınıf, sıra no) → durum.
    /// Rastgele değil sabit seçilir; tasarımdaki öğrenci ve danışmanı atanmamış yeni kayıtlar bu listede yoktur.
    /// </summary>
    private static readonly Dictionary<(int ClassYear, int Sequence), StudentStatus> SpecialStatuses = new()
    {
        [(3, 5)] = StudentStatus.Erasmus,
        [(4, 12)] = StudentStatus.Erasmus,
        [(3, 8)] = StudentStatus.Farabi,
        [(2, 10)] = StudentStatus.Mevlana,
        [(2, 15)] = StudentStatus.TransferredOut,
        [(3, 20)] = StudentStatus.DisciplinarySuspension,
        [(2, 25)] = StudentStatus.Withdrawn
    };

    /// <summary>Uzaklaştırma cezası sona ermiş, okula devam eden öğrenci (disiplin cezası işareti var, durumu aktif).</summary>
    private static readonly (int ClassYear, int Sequence) PastDisciplinaryPenalty = (4, 21);

    private sealed record TermInfo(ObisTerm Term, int StartYear, int Order);

    /// <summary>Güncel dönemde kaldığı dersleri tekrar almayan öğrenciler (sıra numarası 7'nin katı).</summary>
    public static bool SkipsRetakeThisTerm(int sequence, string number) => sequence % 7 == 0 && number != FixedStudentNumber;

    private static bool SkipsRetakeThisTerm(StudentProfile p) => SkipsRetakeThisTerm(p.Sequence, p.Number);

    /// <summary>Yeni kayıt olup henüz danışmanı atanmamış öğrenci (bölüm yetkilisi atama ekranından atar).</summary>
    private static bool IsUnassignedNewStudent(StudentProfile profile, int currentStartYear) =>
        profile.EntryYear == currentStartYear && profile.Sequence > StudentsPerClass - UnassignedNewStudents;

    private sealed record StudentProfile(
        string Number, string FirstName, string LastName, int EntryYear, int Sequence,
        double Ability, bool AbsenceRisk, bool Frozen);

    private sealed record StudentHistory(ObisStudent Student, List<ObisTermResult> TermResults);

    /// <summary>Son 7 akademik yılın Güz/Bahar dönemleri (yalnızca başlamış olanlar).</summary>
    private static List<TermInfo> BuildTerms(int currentStartYear, DateOnly today)
    {
        var terms = new List<TermInfo>();
        for (var year = currentStartYear - 6; year <= currentStartYear; year++)
        {
            var academicYear = $"{year}-{year + 1}";
            var fall = new ObisTerm(academicYear, TermSeason.Fall, new DateOnly(year, 9, 15), new DateOnly(year + 1, 1, 20));
            var spring = new ObisTerm(academicYear, TermSeason.Spring, new DateOnly(year + 1, 2, 16), new DateOnly(year + 1, 6, 12));
            foreach (var term in new[] { fall, spring }.Where(t => t.StartDate <= today))
            {
                terms.Add(new TermInfo(term, year, terms.Count));
            }
        }
        return terms;
    }

    private static List<ObisAdvisor> BuildAdvisors(FakeRandom random)
    {
        string[] titles = ["Prof. Dr.", "Doç. Dr.", "Dr. Öğr. Üyesi", "Dr. Öğr. Üyesi", "Doç. Dr."];
        var advisors = new List<ObisAdvisor>
        {
            new(FixedAdvisorStaffCode, "Dr. Öğr. Üyesi", "Ayşe", "Kaya", DepartmentCode, $"ayse.kaya@{StaffEmailDomain}")
        };
        for (var i = 0; i < titles.Length; i++)
        {
            var firstName = random.Pick(FakeNames.FirstNames);
            var lastName = random.Pick(FakeNames.LastNames);
            var email = $"{ToAscii(firstName)}.{ToAscii(lastName)}{i + 2}@{StaffEmailDomain}";
            advisors.Add(new ObisAdvisor($"P{1002 + i}", titles[i], firstName, lastName, DepartmentCode, email));
        }
        return advisors;
    }

    private static List<StudentProfile> BuildStudentProfiles(FakeRandom random, int currentStartYear)
    {
        var profiles = new List<StudentProfile>
        {
            // Tasarımdaki örnek: ortalaması düşük, ders tekrarı ve devamsızlık riski olan öğrenci
            new(FixedStudentNumber, "Mehmet", "Yılmaz", 2022, 34, Ability: 0.44, AbsenceRisk: true, Frozen: false)
        };

        // 1–4. sınıflar + birkaç uzatmalı (5. ve 6. yılında) öğrenci
        var cohorts = Enumerable.Range(0, 4).Select(k => (EntryYear: currentStartYear - k, Count: StudentsPerClass))
            .Append((EntryYear: currentStartYear - 4, Count: 6))
            .Append((EntryYear: currentStartYear - 5, Count: 3));

        foreach (var (entryYear, count) in cohorts)
        {
            for (var sequence = 1; sequence <= count; sequence++)
            {
                var number = $"{entryYear % 100:00}0201{sequence:000}";
                if (number == FixedStudentNumber)
                {
                    continue;
                }

                var roll = random.Double();
                var ability = roll switch
                {
                    < 0.10 => random.Double(0.30, 0.42),   // akademik risk (GANO < 2.00 olasılığı yüksek)
                    < 0.30 => random.Double(0.50, 0.62),
                    _ => random.Double(0.62, 0.95)
                };
                profiles.Add(new StudentProfile(
                    number, random.Pick(FakeNames.FirstNames), random.Pick(FakeNames.LastNames), entryYear, sequence, ability,
                    AbsenceRisk: random.Double() < 0.08,
                    Frozen: random.Double() < 0.02));
            }
        }
        return profiles;
    }

    /// <summary>
    /// Öğrencinin girişinden bugüne her dönem aldığı dersleri ve notlarını içeride simüle eder; dışarı yalnızca dönem
    /// ortalamaları, GANO ve AKTS toplamları çıkar.
    /// </summary>
    private static StudentHistory SimulateHistory(StudentProfile p, List<TermInfo> terms, DateOnly today, FakeRandom random)
    {
        var termResults = new List<ObisTermResult>();
        var currentTermEcts = 0;
        var attempts = new Dictionary<string, int>();                 // ders kodu -> kaç kez alındı
        var latestGrade = new Dictionary<string, (decimal Points, bool Passed)>();

        foreach (var info in terms.Where(t => t.StartYear >= p.EntryYear))
        {
            var term = info.Term;
            var isCurrent = term.EndDate >= today;
            if (isCurrent && p.Frozen)
            {
                continue;                                              // kaydını donduran öğrenci bu dönem ders almaz
            }

            var yearIndex = info.StartYear - p.EntryYear;
            var semester = yearIndex * 2 + (term.Season == TermSeason.Fall ? 1 : 2);
            var seasonParity = term.Season == TermSeason.Fall ? 1 : 0;

            // O yarıyılın dersleri + aynı dönemde açılan, daha önce kalınmış dersler (tekrar).
            // Deterministik bir grup güncel dönemde kaldığı dersleri tekrar almaz (üretilen verinin çeşitliliği için).
            var skipsRetake = isCurrent && SkipsRetakeThisTerm(p);
            var taken = Courses
                .Where(c => c.Semester == semester ||
                            (!skipsRetake && c.Semester < semester && c.Semester % 2 == seasonParity &&
                             latestGrade.TryGetValue(c.Code, out var g) && !g.Passed))
                .ToList();

            var weighted = 0m;
            var gradedEcts = 0;
            var earnedEcts = 0;
            var absenceRiskCourse = isCurrent && p.AbsenceRisk && taken.Count > 0 ? random.Pick(taken).Code : null;

            foreach (var course in taken)
            {
                var attempt = attempts.GetValueOrDefault(course.Code) + 1;
                attempts[course.Code] = attempt;

                // Devamsızlık artık verilmez; çekiliş rastgele sayı sırası (ve böylece diğer öğrencilerin notları) değişmesin diye kalır
                _ = course.Code == absenceRiskCourse ? AbsenceLimit - 1 : random.Number(0, 2);
                if (isCurrent)
                {
                    currentTermEcts += course.Ects;
                    continue;
                }

                // Tekrar alınan derste biraz daha başarılı olunur
                var score = p.Ability + (attempt - 1) * 0.08 + random.Double(-0.30, 0.30);
                var (_, points, _) = GradeScale.First(g => score >= g.MinScore);
                var passed = points >= 1.0m;

                latestGrade[course.Code] = (points, passed);
                weighted += points * course.Ects;
                gradedEcts += course.Ects;
                if (passed)
                {
                    earnedEcts += course.Ects;
                }
            }

            if (!isCurrent && gradedEcts > 0)
            {
                termResults.Add(new ObisTermResult(p.Number, term.AcademicYear, term.Season,
                    Math.Round(weighted / gradedEcts, 2), earnedEcts));
            }
        }

        // GANO: her dersin en son notu, AKTS ağırlıklı
        var ectsByCode = Courses.ToDictionary(c => c.Code, c => c.Ects);
        var totalEcts = latestGrade.Sum(g => ectsByCode[g.Key]);
        decimal? gpa = totalEcts == 0
            ? null
            : Math.Round(latestGrade.Sum(g => g.Value.Points * ectsByCode[g.Key]) / totalEcts, 2);
        var passedEcts = latestGrade.Where(g => g.Value.Passed).Sum(g => ectsByCode[g.Key]);

        var currentStartYear = terms.Max(t => t.StartYear);
        var yearsStudied = currentStartYear - p.EntryYear + 1;
        var classYear = Math.Min(4, yearsStudied);
        var key = (classYear, p.Sequence);
        var special = p.Number == FixedStudentNumber ? (StudentStatus?)null
            : SpecialStatuses.TryGetValue(key, out var st) ? st : null;

        // Tüm dersleri geçen öğrenci: 6. yılındakiler mezun olmuş, daha yenileri "mezun olabilir" (diploması bekleniyor)
        var passedAll = passedEcts == ectsByCode.Values.Sum();
        var status = passedAll && yearsStudied >= 6 ? StudentStatus.Graduated
            : special ?? (p.Frozen ? StudentStatus.Frozen : StudentStatus.Active);

        var student = new ObisStudent(
            p.Number, p.FirstName, p.LastName, DepartmentCode,
            ClassYear: classYear,
            Status: status,
            Email: $"{p.Number}@{StudentEmailDomain}",
            EnrolledOn: new DateOnly(p.EntryYear, 9, 1),
            Gpa: gpa,
            TotalEcts: passedEcts,
            EducationType: p.Sequence % 4 == 0 ? EducationType.Evening : EducationType.Day,
            CanGraduate: passedAll && status != StudentStatus.Graduated,
            HasDisciplinaryPenalty: status == StudentStatus.DisciplinarySuspension || key == PastDisciplinaryPenalty,
            ExceedsNormalDuration: yearsStudied > 4 && status != StudentStatus.Graduated,
            // Bu dönem okulda olmayanların (değişim programı, uzaklaştırma, ayrılmış, dondurmuş) kayıtlı AKTS'si olmaz
            CurrentTermEcts: status is StudentStatus.Active or StudentStatus.Graduated ? currentTermEcts : 0);

        return new StudentHistory(student, termResults);
    }

    /// <summary>E-posta adresleri için Türkçe karakterleri ASCII'ye çevirir.</summary>
    private static string ToAscii(string value)
    {
        var map = new Dictionary<char, char>
        {
            ['ç'] = 'c', ['ğ'] = 'g', ['ı'] = 'i', ['ö'] = 'o', ['ş'] = 's', ['ü'] = 'u',
            ['Ç'] = 'c', ['Ğ'] = 'g', ['İ'] = 'i', ['I'] = 'i', ['Ö'] = 'o', ['Ş'] = 's', ['Ü'] = 'u'
        };
        var sb = new StringBuilder();
        foreach (var ch in value.Where(c => !char.IsWhiteSpace(c)))
        {
            sb.Append(map.TryGetValue(ch, out var mapped) ? mapped : char.ToLowerInvariant(ch));
        }
        return sb.ToString();
    }
}
