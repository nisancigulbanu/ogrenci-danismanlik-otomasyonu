import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link, useLocation, useParams, useSearchParams } from 'react-router'
import { ApiError } from '../../api/client'
import { studentsApi } from '../../api/students'
import type { CurrentCourse, StudentDetail } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Badge } from '../../components/Badge'
import { Card } from '../../components/Card'
import { ObsPanel } from '../../components/ObsPanel'
import { Spinner } from '../../components/Spinner'
import { StatTile } from '../../components/StatTile'
import tableStyles from '../../components/Table.module.css'
import { TermGpaChart } from '../../components/TermGpaChart'
import { newNoteValuesFrom } from '../../lib/appointments'
import { DocumentsTable } from '../documents/AdvisorDocumentsPage'
import { educationTypeLabels, formatGpa, formatMonthYear, isGpaBelow, studentStatusLabels } from '../../lib/format'
import { infoFormsApi } from '../../api/infoForms'
import { InfoFormCard } from '../infoForm/InfoFormCard'
import { PhotoOrAvatar } from '../infoForm/PhotoCard'
import { AdvisorHistoryCard } from './AdvisorHistoryCard'
import { ScholarshipScoreCard } from './ScholarshipScoreCard'
import { AlertsCard } from './AlertsCard'
import { CurriculumProgressCard } from './CurriculumProgressCard'
import styles from './StudentDetailPage.module.css'
import { MeetingNotesCard } from './MeetingNotesTimeline'
import { StudentAppointmentsCard } from './StudentAppointmentsCard'
import { TranscriptDialog } from './TranscriptDialog'

type DetailMode = 'advisor' | 'department'

/**
 * Öğrenci detay (tasarım: "6 · Öğrenci detay.png").
 * Üstte OBS'den gelen salt okunur bilgiler (gri çerçeve), altta danışmanlık kayıtları (görüşme notları) ve uyarılar.
 * mode="department": bölüm başkanı danışmanın gördüğü her şeyi salt okunur görür. Hangi butonların görüneceğine
 * sunucu karar verir (canCreate / canEdit / canReview ...); bu ekran yalnızca sunucunun izin verdiğini gösterir.
 */
export function StudentDetailPage({ mode = 'advisor' }: { mode?: DetailMode }) {
  const id = Number(useParams().id)
  const location = useLocation()
  const listSearch = (location.state as { listSearch?: string } | null)?.listSearch
  const listBase = mode === 'advisor' ? '/ogrencilerim' : '/ogrenciler'
  const listPath = `${listBase}${listSearch ? `?${listSearch}` : ''}`

  const query = useQuery({
    queryKey: ['student', id],
    queryFn: () => studentsApi.detail(id),
    enabled: Number.isInteger(id) && id > 0,
  })

  const name = query.data ? `${query.data.firstName} ${query.data.lastName}` : ''

  return (
    <>
      <nav className={styles.breadcrumb} aria-label="Konum">
        <Link to={listPath}>{mode === 'advisor' ? 'Öğrencilerim' : 'Öğrenciler'}</Link>
        <span aria-hidden="true">/</span>
        <span aria-current="page">{name || 'Öğrenci'}</span>
      </nav>

      {query.isError ? (
        <Alert>{query.error instanceof ApiError ? query.error.message : 'Öğrenci bilgileri yüklenemedi.'}</Alert>
      ) : query.isPending ? (
        <Spinner label="Öğrenci bilgileri yükleniyor" />
      ) : (
        <StudentDetailView student={query.data} mode={mode} />
      )}
    </>
  )
}

function StudentDetailView({ student, mode }: { student: StudentDetail; mode: DetailMode }) {
  const isAdvisor = mode === 'advisor'
  const [searchParams, setSearchParams] = useSearchParams()
  // Tamamlanan randevudan "Görüşme notu yaz" ile gelindiyse not formu tarih, tür ve konu dolu açılır (yalnızca danışman)
  const newNoteValues = isAdvisor ? newNoteValuesFrom(searchParams) : undefined
  const [showTranscript, setShowTranscript] = useState(false)
  const name = `${student.firstName} ${student.lastName}`
  // Fotoğraf bilgisi bilgi formu yanıtında (InfoFormCard ile aynı sorgu anahtarı: tek istek atılır)
  const infoForm = useQuery({ queryKey: ['info-form', student.id], queryFn: () => infoFormsApi.getForStudent(student.id) })
  // Eşik bölüm ayarından gelir (sunucu)
  const threshold = student.gpaRiskThreshold
  const gpaAtRisk = isGpaBelow(student.gpa, threshold)
  const lastTermAtRisk = isGpaBelow(student.lastTermGpa, threshold)

  return (
    <div className={styles.layout}>
      <ObsPanel title="Öğrenci bilgileri" lastSyncedAt={student.obisLastSyncedAt}>
        <div className={styles.identityCard}>
          <div className={styles.identity}>
            <PhotoOrAvatar path={`/api/students/${student.id}/photo`} uploadedAt={infoForm.data?.photoUploadedAt} name={name} size={72} />
            <div className={styles.identityText}>
              <h1 className={styles.name}>{name}</h1>
              <p>
                {student.studentNumber} · {student.departmentName} · {student.classYear}. sınıf ·{' '}
                {educationTypeLabels[student.educationType]}
              </p>
              <p>
                {student.email} · Kayıt: {formatMonthYear(student.enrolledOn)}
              </p>
              {!isAdvisor ? (
                <p>Danışman: {student.advisor ? `${student.advisor.title} ${student.advisor.firstName} ${student.advisor.lastName}` : 'atanmamış'}</p>
              ) : null}
              {/* OBİS durum ve işaretleri: renk tek başına anlam taşımaz, her rozetin metni var */}
              <ul className={styles.flags} aria-label="OBS durum bilgileri">
                <li>
                  <Badge tone={student.status === 'Active' ? 'success' : 'neutral'}>{studentStatusLabels[student.status]}</Badge>
                </li>
                {student.canGraduate ? (
                  <li>
                    <Badge tone="success">Mezun olabilir</Badge>
                  </li>
                ) : null}
                {student.hasDisciplinaryPenalty ? (
                  <li>
                    <Badge tone="warning">Disiplin cezası var</Badge>
                  </li>
                ) : null}
                {student.exceedsNormalDuration ? (
                  <li>
                    <Badge tone="warning">Normal öğrenim süresini aştı</Badge>
                  </li>
                ) : null}
              </ul>
            </div>
          </div>
          <div className={styles.tiles}>
            <StatTile label="GANO" value={formatGpa(student.gpa)} warning={gpaAtRisk} warningText={`${threshold.toFixed(2)} altı`} />
            <StatTile label="Son dönem" value={formatGpa(student.lastTermGpa)} warning={lastTermAtRisk} warningText={`${threshold.toFixed(2)} altı`} />
            <StatTile label="AKTS" value={student.totalEcts} suffix={`/ ${student.graduationEcts}`} />
            <StatTile label="Bu dönem" value={student.currentTermEcts} suffix="AKTS" />
          </div>
        </div>

        <div className={styles.obsGrid}>
          <Card title={student.currentTermLabel ? `Bu dönem aldığı dersler (${student.currentTermLabel})` : 'Bu dönem aldığı dersler'}>
            <CurrentCoursesTable courses={student.currentCourses} />
            <button type="button" className={styles.linkButton} onClick={() => setShowTranscript(true)}>
              Tam transkripti görüntüle
            </button>
          </Card>
          <Card title="Dönem ortalamaları">
            <TermGpaChart results={student.termResults} threshold={threshold} />
          </Card>
        </div>
        {/* OBS ders kayıtları + bölüm müfredatı karşılaştırması (rapor F8). Ders ekranları 5.9'da kaldırılacağı için
            bölüm başkanına açılmadı. */}
        {isAdvisor ? (
          <div className={styles.fullWidth}>
            <CurriculumProgressCard studentId={student.id} />
          </div>
        ) : null}
      </ObsPanel>

      {/* Danışmanlık verileri: beyaz kartlar, OBS çerçevesinin dışında */}
      <div className={styles.advisingGrid}>
        <MeetingNotesCard
          studentId={student.id}
          newNoteValues={newNoteValues}
          onNewNoteClosed={newNoteValues ? () => setSearchParams({}, { replace: true }) : undefined}
        />
        <AlertsCard studentId={student.id} />
      </div>

      {/* Randevular (3.4): danışman kendisiyle olanları, bölüm başkanı tümünü salt okunur görür */}
      <StudentAppointmentsCard studentId={student.id} readOnly={!isAdvisor} />

      {/* Burs (yemek bursu) puanı (5.7): danışman ve bölüm başkanı görür; ayarları bölüm başkanı değiştirir */}
      <ScholarshipScoreCard studentId={student.id} canEditSettings={!isAdvisor} />

      {/* Öğrencinin doldurduğu bilgi formu (5.4), salt okunur */}
      <InfoFormCard studentId={student.id} />

      {/* Hangi danışman hangi tarihler arasında (danışman değişince notlar öğrencide kalır) */}
      <AdvisorHistoryCard studentId={student.id} />

      {/* Öğrencinin ilettiği belgeler (3.2); danışman buradan da inceler, bölüm başkanı yalnızca görüntüler */}
      <DocumentsTable title="Belgeler" view="All" empty="Öğrenci henüz belge iletmedi." studentId={student.id} />

      {showTranscript ? <TranscriptDialog studentId={student.id} studentName={name} onClose={() => setShowTranscript(false)} /> : null}
    </div>
  )
}

function CurrentCoursesTable({ courses }: { courses: CurrentCourse[] }) {
  if (courses.length === 0) {
    return <p className={styles.placeholder}>Bu dönem ders kaydı yok.</p>
  }
  return (
    <div className={tableStyles.scroll}>
      <table className={tableStyles.table}>
        <thead>
          <tr>
            <th scope="col">Kod</th>
            <th scope="col">Ders</th>
            <th scope="col">AKTS</th>
            <th scope="col">Devamsızlık</th>
          </tr>
        </thead>
        <tbody>
          {courses.map((course) => {
            // Sınıra bir hafta (veya daha az) kaldıysa turuncu
            const nearLimit =
              course.absenceNearLimit
            return (
              <tr key={course.code}>
                <td className={tableStyles.numeric}>{course.code}</td>
                <td className={tableStyles.strong}>
                  {course.name}
                  {course.isRepeat ? (
                    <>
                      {' '}
                      <Badge>Tekrar</Badge>
                    </>
                  ) : null}
                </td>
                <td className={tableStyles.numeric}>{course.ects}</td>
                <td className={`${tableStyles.numeric} ${nearLimit ? tableStyles.warningText : ''}`}>
                  {course.absenceCount === null ? '—' : `${course.absenceCount} / ${course.absenceLimit}`}
                  {nearLimit ? <span className="visually-hidden"> (sınıra yakın)</span> : null}
                </td>
              </tr>
            )
          })}
        </tbody>
      </table>
    </div>
  )
}
