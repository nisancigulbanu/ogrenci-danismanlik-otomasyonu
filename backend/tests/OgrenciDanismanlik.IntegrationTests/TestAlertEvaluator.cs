using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Alerts;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Curricula;
using OgrenciDanismanlik.Application.Notifications;
using OgrenciDanismanlik.Application.Terms;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>DI olmadan (ör. senkronizasyon testlerinde) gerçek uyarı değerlendiricisini kurar.</summary>
public static class TestAlertEvaluator
{
    public static AlertEvaluator Create(AppDbContext db, TimeProvider time) =>
        new(db, new TermCalendar(db, AppClock.Turkey(time)),
            new CurriculumProgressCalculator(db, new DepartmentCurriculumResolver(db), new EnrollmentBasedOfferedCourses(db),
                Options.Create(new AcademicOptions())),
            time,
            new Notifier(db, AppClock.Turkey(time)));
}
