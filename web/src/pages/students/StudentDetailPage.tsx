import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link, useLocation, useParams, useSearchParams } from 'react-router'
import { ApiError } from '../../api/client'
import { studentsApi } from '../../api/students'
import type { CurrentCourse, StudentDetail } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Avatar } from '../../components/Avatar'
import { Badge } from '../../components/Badge'
import { Card } from '../../components/Card'
import { ObsPanel } from '../../components/ObsPanel'
import { Spinner } from '../../components/Spinner'
import { StatTile } from '../../components/StatTile'
import tableStyles from '../../components/Table.module.css'
import { TermGpaChart } from '../../components/TermGpaChart'
import { newNoteValuesFrom } from '../../lib/appointments'
import { DocumentsTable } from '../documents/AdvisorDocumentsPage'
import { formatGpa, formatMonthYear, isGpaBelow, studentStatusLabels } from '../../lib/format'
import { AlertsCard } from './AlertsCard'
import { CurriculumProgressCard } from './CurriculumProgressCard'
import styles from './StudentDetailPage.module.css'
import { MeetingNotesCard } from './MeetingNotesTimeline'
import { StudentAppointmentsCard } from './StudentAppointmentsCard'
import { TranscriptDialog } from './TranscriptDialog'

/**
 * Öğrenci detay (tasarım: "6 · Öğrenci detay.png").
 * Üstte OBS'den gelen salt okunur bilgiler (gri çerçeve), altta danışmanlık kayıtları (görüşme notları) ve uyarılar.
 */
export function StudentDetailPage() {
  const id = Number(useParams().id)
  const location = useLocation()
  const listSearch = (location.state as { listSearch?: string } | null)?.listSearch
  const listPath = `/ogrencilerim${listSearch ? `?${listSearch}` : ''}`

  const query = useQuery({
    queryKey: ['student', id],
    queryFn: () => studentsApi.detail(id),
    enabled: Number.isInteger(id) && id > 0,
  })

  const name = query.data ? `${query.data.firstName} ${query.data.lastName}` : ''

  return (
    <>
      <nav className={styles.breadcrumb} aria-label="Konum">
        <Link to={listPath}>Öğrencilerim</Link>
        <span aria-hidden="true">/</span>
        <span aria-current="page">{name || 'Öğrenci'}</span>
      </nav>

      {query.isError ? (
        <Alert>{query.error instanceof ApiError ? query.error.message : 'Öğrenci bilgileri yüklenemedi.'}</Alert>
      ) : query.isPending ? (
        <Spinner label="Öğrenci bilgileri yükleniyor" />
      ) : (
        <StudentDetailView student={query.data} />
      )}
    </>
  )
}

function StudentDetailView({ student }: { student: StudentDetail }) {
  const [searchParams, setSearchParams] = useSearchParams()
  // Tamamlanan randevudan "Görüşme notu yaz" ile gelindiyse not formu tarih, tür ve konu dolu açılır
  const newNoteValues = newNoteValuesFrom(searchParams)
  const [showTranscript, setShowTranscript] = useState(false)
  const name = `${student.firstName} ${student.lastName}`
  // Eşik bölüm ayarından gelir (sunucu)
  const threshold = student.gpaRiskThreshold
  const gpaAtRisk = isGpaBelow(student.gpa, threshold)
  const lastTermAtRisk = isGpaBelow(student.lastTermGpa, threshold)

  return (
    <div className={styles.layout}>
      <ObsPanel title="Öğrenci bilgileri" lastSyncedAt={student.obisLastSyncedAt}>
        <div className={styles.identityCard}>
          <div className={styles.identity}>
            <Avatar name={name} size={72} />
            <div className={styles.identityText}>
              <h1 className={styles.name}>
                {name}
                {student.status !== 'Active' ? (
                  <>
                    {' '}
                    <Badge>{studentStatusLabels[student.status]}</Badge>
                  </>
                ) : null}
              </h1>
              <p>
                {student.studentNumber} · {student.departmentName} · {student.classYear}. sınıf
              </p>
              <p>
                {student.email} · Kayıt: {formatMonthYear(student.enrolledOn)}
              </p>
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
        {/* OBS ders kayıtları + bölüm müfredatı karşılaştırması (rapor F8, Senaryo 1 adım 2) */}
        <div className={styles.fullWidth}>
          <CurriculumProgressCard studentId={student.id} />
        </div>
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

      {/* Bu danışmanla olan randevular (3.4) */}
      <StudentAppointmentsCard studentId={student.id} />

      {/* Öğrencinin ilettiği belgeler (3.2); danışman buradan da inceler */}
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
