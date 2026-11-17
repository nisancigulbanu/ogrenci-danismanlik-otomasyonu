import { useQuery } from '@tanstack/react-query'
import { ApiError } from '../../api/client'
import { studentsApi } from '../../api/students'
import { Alert } from '../../components/Alert'
import { Badge } from '../../components/Badge'
import { Dialog } from '../../components/Dialog'
import { Spinner } from '../../components/Spinner'
import tableStyles from '../../components/Table.module.css'
import { formatGpa } from '../../lib/format'
import styles from './TranscriptDialog.module.css'

/** Tam transkript: tüm dönemlerin dersleri ve harf notları (OBS, salt okunur). */
export function TranscriptDialog({ studentId, studentName, onClose }: { studentId: number; studentName: string; onClose: () => void }) {
  const query = useQuery({ queryKey: ['transcript', studentId], queryFn: () => studentsApi.transcript(studentId) })

  return (
    <Dialog title={`Transkript · ${studentName}`} onClose={onClose}>
      {query.isError ? (
        <Alert>{query.error instanceof ApiError ? query.error.message : 'Transkript yüklenemedi.'}</Alert>
      ) : query.isPending ? (
        <Spinner label="Transkript yükleniyor" />
      ) : (
        <div className={styles.terms}>
          <p className={styles.summary}>GANO: {formatGpa(query.data.gpa)}</p>
          {query.data.terms.map((term) => (
            <section key={`${term.academicYear}-${term.season}`} aria-label={term.label}>
              <h3 className={styles.termTitle}>
                {term.label}
                {term.termGpa !== null ? <span className={styles.termGpa}>Dönem ortalaması {formatGpa(term.termGpa)}</span> : null}
              </h3>
              <table className={tableStyles.table}>
                <thead>
                  <tr>
                    <th scope="col">Kod</th>
                    <th scope="col">Ders</th>
                    <th scope="col">Kredi</th>
                    <th scope="col">AKTS</th>
                    <th scope="col">Not</th>
                  </tr>
                </thead>
                <tbody>
                  {term.courses.map((course) => (
                    <tr key={course.code}>
                      <td className={tableStyles.numeric}>{course.code}</td>
                      <td>
                        {course.name}
                        {course.attemptNumber > 1 ? (
                          <>
                            {' '}
                            <Badge>Tekrar</Badge>
                          </>
                        ) : null}
                      </td>
                      <td className={tableStyles.numeric}>{course.credit}</td>
                      <td className={tableStyles.numeric}>{course.ects}</td>
                      <td className={course.status === 'Failed' ? tableStyles.warningText : tableStyles.strong}>
                        {course.letterGrade ?? 'Devam ediyor'}
                        {course.status === 'Failed' ? <span className="visually-hidden"> (kaldı)</span> : null}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </section>
          ))}
        </div>
      )}
    </Dialog>
  )
}
