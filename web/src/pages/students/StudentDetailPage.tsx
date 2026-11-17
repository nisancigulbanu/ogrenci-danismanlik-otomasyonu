import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link, useLocation, useParams } from 'react-router'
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
import { formatGpa, formatMonthYear, GPA_RISK_THRESHOLD, isGpaAtRisk, studentStatusLabels } from '../../lib/format'
import styles from './StudentDetailPage.module.css'
import { TranscriptDialog } from './TranscriptDialog'

/**
 * Öğrenci detay (tasarım: "6 · Öğrenci detay.png").
 * Üstte OBS'den gelen salt okunur bilgiler (gri çerçeve), altta danışmanlık kayıtları (2. aşamada dolacak).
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
  const [showTranscript, setShowTranscript] = useState(false)
  const name = `${student.firstName} ${student.lastName}`
  const gpaAtRisk = isGpaAtRisk(student.gpa)
  const lastTermAtRisk = isGpaAtRisk(student.lastTermGpa)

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
            <StatTile label="GANO" value={formatGpa(student.gpa)} warning={gpaAtRisk} warningText={`${GPA_RISK_THRESHOLD.toFixed(2)} altı`} />
            <StatTile label="Son dönem" value={formatGpa(student.lastTermGpa)} warning={lastTermAtRisk} warningText={`${GPA_RISK_THRESHOLD.toFixed(2)} altı`} />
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
            <TermGpaChart results={student.termResults} />
          </Card>
        </div>
      </ObsPanel>

      {/* Danışmanlık verileri: beyaz kartlar, OBS çerçevesinin dışında */}
      <div className={styles.advisingGrid}>
        <Card title="Danışmanlık kayıtları">
          <p className={styles.placeholder}>
            Görüşme notları 2.1'de, randevular 3.1'de ve belgeler 3.2'de bu bölüme eklenecek.
          </p>
        </Card>
        <Card title="Uyarılar">
          <p className={styles.placeholder}>Akademik risk uyarıları 2.3'te eklenecek.</p>
          <p className={styles.note}>Uyarılar OBS verisinden sistem kurallarıyla üretilir.</p>
        </Card>
      </div>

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
              course.absenceCount !== null && course.absenceLimit !== null && course.absenceCount >= course.absenceLimit - 1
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
