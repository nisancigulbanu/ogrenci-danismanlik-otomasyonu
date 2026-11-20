import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { ApiError } from '../../api/client'
import { curriculumApi } from '../../api/curriculum'
import type { MissingCourse } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Badge } from '../../components/Badge'
import { Card } from '../../components/Card'
import { Spinner } from '../../components/Spinner'
import tableStyles from '../../components/Table.module.css'
import { missingCourseStatusLabels } from '../../lib/format'
import styles from './CurriculumProgressCard.module.css'

/**
 * Mezuniyet için eksik zorunlu dersler (rapor F8): OBS ders kayıtları bölüm müfredatıyla karşılaştırılır (sunucuda).
 * Eksiklerin hepsi gösterilir: geride kalanlar ayrı grupta, ileriki yarıyıllar isteğe bağlı açılır.
 */
export function CurriculumProgressCard({ studentId }: { studentId: number }) {
  const query = useQuery({ queryKey: ['curriculum-progress', studentId], queryFn: () => curriculumApi.progress(studentId) })
  const [showUpcoming, setShowUpcoming] = useState(false)

  return (
    <Card title="Mezuniyet için eksik zorunlu dersler">
      {query.isError ? (
        <Alert>{query.error instanceof ApiError ? query.error.message : 'Müfredat durumu yüklenemedi.'}</Alert>
      ) : query.isPending ? (
        <Spinner label="Müfredat durumu yükleniyor" />
      ) : !query.data.hasCurriculum ? (
        <p className={styles.muted}>Bölüm müfredatı henüz girilmedi; eksik dersler hesaplanamıyor.</p>
      ) : (
        <>
          <p className={styles.summary}>
            {query.data.mandatoryPassed} / {query.data.mandatoryCount} zorunlu ders tamamlandı · {query.data.totalEcts} /{' '}
            {query.data.graduationEcts} AKTS
            <span className={styles.muted}> · {query.data.curriculumName}</span>
          </p>
          {query.data.missing.length === 0 ? (
            <p className={styles.muted}>Eksik zorunlu ders yok.</p>
          ) : (
            <>
              <MissingGroup
                title="Geride kalan"
                description={`Planlandığı yarıyıl geçmiş (öğrenci ${query.data.currentSemester}. yarıyılda)`}
                courses={query.data.missing.filter((m) => m.isOverdue)}
                emptyText="Geride kalan zorunlu ders yok."
              />
              <UpcomingGroup
                courses={query.data.missing.filter((m) => !m.isOverdue)}
                expanded={showUpcoming}
                onToggle={() => setShowUpcoming((v) => !v)}
              />
            </>
          )}
        </>
      )}
    </Card>
  )
}

function MissingGroup({ title, description, courses, emptyText }: { title: string; description: string; courses: MissingCourse[]; emptyText: string }) {
  return (
    <section className={styles.group} aria-label={title}>
      <h3 className={styles.groupTitle}>
        {title} ({courses.length}) <span className={styles.muted}>· {description}</span>
      </h3>
      {courses.length === 0 ? <p className={styles.muted}>{emptyText}</p> : <MissingTable courses={courses} />}
    </section>
  )
}

function UpcomingGroup({ courses, expanded, onToggle }: { courses: MissingCourse[]; expanded: boolean; onToggle: () => void }) {
  if (courses.length === 0) {
    return null
  }
  return (
    <section className={styles.group} aria-label="Bu yarıyıl ve sonrası">
      <h3 className={styles.groupTitle}>
        Bu yarıyıl ve sonrası ({courses.length}){' '}
        <button type="button" className={styles.linkButton} onClick={onToggle} aria-expanded={expanded}>
          {expanded ? 'Gizle' : 'Göster'}
        </button>
      </h3>
      {expanded ? <MissingTable courses={courses} /> : null}
    </section>
  )
}

function MissingTable({ courses }: { courses: MissingCourse[] }) {
  return (
    <div className={tableStyles.scroll}>
      <table className={tableStyles.table}>
        <thead>
          <tr>
            <th scope="col">Yarıyıl</th>
            <th scope="col">Kod</th>
            <th scope="col">Ders</th>
            <th scope="col">AKTS</th>
            <th scope="col">Durum</th>
          </tr>
        </thead>
        <tbody>
          {courses.map((course) => (
            <tr key={course.code}>
              <td className={tableStyles.numeric}>{course.semester}</td>
              <td className={tableStyles.numeric}>{course.code}</td>
              <td className={tableStyles.strong}>{course.name}</td>
              <td className={tableStyles.numeric}>{course.ects}</td>
              <td>
                <div className={styles.badges}>
                  <Badge tone={course.status === 'EnrolledNow' ? 'info' : course.status === 'Failed' ? 'warning' : 'neutral'}>
                    {missingCourseStatusLabels[course.status]}
                  </Badge>
                  {course.isOverdue && course.isOfferedThisTerm && course.status !== 'EnrolledNow' ? (
                    <Badge tone="warning">Bu dönem açık</Badge>
                  ) : null}
                </div>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}
