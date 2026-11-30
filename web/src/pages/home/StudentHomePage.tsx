import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router'
import { appointmentsApi } from '../../api/appointments'
import { dashboardApi } from '../../api/dashboard'
import { infoFormsApi } from '../../api/infoForms'
import type { SharedNote, StudentAcademicSummary, StudentDashboard, StudentDashboardAppointment } from '../../api/types'
import { AdvisorCard } from '../../components/AdvisorCard'
import { Alert } from '../../components/Alert'
import { Badge } from '../../components/Badge'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { DateBox } from '../../components/DateBox'
import { ObsPanel } from '../../components/ObsPanel'
import { PageHeader } from '../../components/PageHeader'
import { Spinner } from '../../components/Spinner'
import { StatTile } from '../../components/StatTile'
import tableStyles from '../../components/Table.module.css'
import { appointmentSubtitle, formatDayLong, formatTime } from '../../lib/appointments'
import { formatGpa, formatLongDateWithWeekday } from '../../lib/format'
import { absenceText, homeSummary, mandatoryNote } from '../../lib/studentHome'
import { errorText, useAppointmentMutation } from '../appointments/useAppointmentMutation'
import { SharedNoteEntry, SharedNotesDialog } from './SharedNotes'
import styles from './StudentHomePage.module.css'

/**
 * Öğrenci ana sayfası (rapor Bölüm 4 ve 12: danışman bilgisi, yaklaşan randevu, akademik özet). Tasarımda bu ekran yok;
 * öğrenci kabuğu (tasarım 13, 14) ve danışman panelinin kart kalıbı (tasarım 4) izlenir.
 * Tüm veri tek istekte sunucudan gelir; uyarılar, GANO eşiği ve danışmanın takip bilgisi bu yanıtta hiç yoktur (K-20, K-34).
 */
export function StudentHomePage() {
  const query = useQuery({ queryKey: ['student-dashboard'], queryFn: dashboardApi.student })

  if (query.isError) {
    return (
      <>
        <PageHeader title="Ana sayfa" />
        <Alert>{errorText(query.error, 'Ana sayfa yüklenemedi.')}</Alert>
      </>
    )
  }
  if (query.isPending) {
    return <Spinner label="Ana sayfa yükleniyor" />
  }
  return <Home data={query.data} />
}

function Home({ data }: { data: StudentDashboard }) {
  // Form doldurulmadıysa hatırlatma (5.4); istek başarısız olursa hatırlatma gösterilmez, ana sayfa etkilenmez
  const infoForm = useQuery({ queryKey: ['info-form', 'mine'], queryFn: infoFormsApi.getMine })
  return (
    <>
      <PageHeader title={`Hoş geldiniz, ${data.firstName}`} description={`${formatLongDateWithWeekday(data.today)} · ${homeSummary(data)}`} />

      {data.advisor ? (
        <AdvisorCard advisor={data.advisor} actions={<Link to="/randevularim">Randevu talep et</Link>} />
      ) : (
        <div className={styles.notice}>
          <Alert variant="info">Henüz atanmış bir danışmanınız yok. Danışmanınız atandığında bilgileri burada görünür.</Alert>
        </div>
      )}

      {infoForm.data && !infoForm.data.fields ? (
        <div className={styles.notice}>
          <Alert variant="info">
            Danışmanlık bilgi formunuzu henüz doldurmadınız. <Link to="/bilgi-formum">Formu doldur</Link>
          </Alert>
        </div>
      ) : null}

      <div className={styles.columns}>
        <div className={styles.column}>
          <AcademicSummary academic={data.academic} />
          <SharedNotesCard notes={data.sharedNotes} total={data.sharedNoteCount} />
        </div>
        <div className={`${styles.column} ${styles.actionColumn}`}>
          <AppointmentsCard data={data} />
          <DocumentsCard corrections={data.documentCorrectionCount} pending={data.documentPendingCount} />
        </div>
      </div>
    </>
  )
}

/** OBİS verisi: gri çerçeve. GANO nötr gösterilir (eşik öğrenciye dönmez); yalnızca devamsızlığı sınıra yakın dersler vurgulanır. */
function AcademicSummary({ academic }: { academic: StudentAcademicSummary }) {
  return (
    <ObsPanel title="Akademik özet" lastSyncedAt={academic.obisLastSyncedAt}>
      <div className={styles.tiles}>
        <StatTile label="GANO" value={formatGpa(academic.gpa)} />
        <StatTile label="Son dönem" value={formatGpa(academic.lastTermGpa)} />
        <StatTile label="AKTS" value={academic.totalEcts} suffix={`/ ${academic.graduationEcts}`} />
        <StatTile
          label="Geçilen zorunlu ders"
          value={academic.hasCurriculum ? academic.mandatoryPassed : '—'}
          suffix={academic.hasCurriculum ? `/ ${academic.mandatoryCount}` : undefined}
        />
      </div>
      <p className={styles.tileNote}>{mandatoryNote(academic)}</p>

      <Card
        className={styles.coursesCard}
        title={academic.currentTermLabel ? `Bu dönem aldığınız dersler (${academic.currentTermLabel})` : 'Bu dönem aldığınız dersler'}
      >
        {academic.currentCourses.length === 0 ? (
          <p className={styles.empty}>Bu dönem ders kaydınız yok.</p>
        ) : (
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
                {academic.currentCourses.map((course) => (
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
                    <td className={`${tableStyles.numeric} ${course.absenceNearLimit ? tableStyles.warningText : ''}`}>
                      {absenceText(course)}
                      {course.absenceNearLimit ? (
                        <>
                          {' '}
                          <Badge tone="warning">Sınıra yakın</Badge>
                        </>
                      ) : null}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
        <p className={styles.note}>Toplam {academic.currentTermEcts} AKTS. Devamsızlık sınırı derse göre OBİS'ten gelir.</p>
      </Card>
    </ObsPanel>
  )
}

/** Yaklaşan randevu ve danışmanın önerdiği saatler; öneri buradan kabul edilebilir, reddetmek Randevularım'dadır. */
function AppointmentsCard({ data }: { data: StudentDashboard }) {
  const accept = useAppointmentMutation((id: number) => appointmentsApi.accept(id))
  const next = data.nextAppointment
  return (
    <Card title="Randevularım" actions={<Link to="/randevularim" className={styles.link}>Tümünü gör</Link>}>
      {accept.isError ? <Alert>{errorText(accept.error, 'Öneri kabul edilemedi.')}</Alert> : null}

      <h3 className={styles.subTitle}>Yaklaşan randevu</h3>
      {next ? (
        <ul className={styles.list}>
          <AppointmentRow appointment={next} />
        </ul>
      ) : (
        <p className={styles.empty}>Onaylanmış yaklaşan randevunuz yok.</p>
      )}
      {data.upcomingCount > 1 ? <p className={styles.more}>{data.upcomingCount - 1} randevu daha</p> : null}

      {data.proposals.length > 0 ? (
        <>
          <h3 className={styles.subTitle}>Yanıtınızı bekleyen saat önerileri</h3>
          <ul className={styles.proposalList}>
            {data.proposals.map((p) => (
              <li key={p.id} className={styles.proposal}>
                <div className={styles.rowTitle}>
                  Önerilen saat: {formatDayLong(p.date)}, {formatTime(p.startTime)}
                </div>
                <div className={styles.rowMeta}>{appointmentSubtitle(p)}</div>
                <div className={styles.proposalActions}>
                  <Button loading={accept.isPending && accept.variables === p.id} onClick={() => accept.mutate(p.id)}>
                    Kabul et
                  </Button>
                  <Link to="/randevularim" className={styles.link}>
                    Randevularım'da yanıtla
                  </Link>
                </div>
              </li>
            ))}
          </ul>
          {data.proposedCount > data.proposals.length ? (
            <Link to="/randevularim" className={styles.moreLink}>
              {data.proposedCount - data.proposals.length} öneri daha
            </Link>
          ) : null}
        </>
      ) : null}

      {data.pendingRequestCount > 0 ? (
        <p className={styles.note}>Danışmanınızın yanıtını bekleyen {data.pendingRequestCount} talebiniz var.</p>
      ) : null}
    </Card>
  )
}

function AppointmentRow({ appointment }: { appointment: StudentDashboardAppointment }) {
  return (
    <li className={styles.row}>
      <DateBox date={appointment.date} />
      <div className={styles.rowMain}>
        <div className={styles.rowTitle}>
          <span className="visually-hidden">{formatDayLong(appointment.date)}, </span>
          {formatTime(appointment.startTime)}
        </div>
        <div className={styles.rowMeta}>{appointmentSubtitle(appointment)}</div>
      </div>
      <Badge tone="success">Onaylandı</Badge>
    </li>
  )
}

/** Belge durumu yalnızca sayı olarak; ayrıntı ve düzeltilmiş sürüm gönderme Belgelerim'dedir. */
function DocumentsCard({ corrections, pending }: { corrections: number; pending: number }) {
  return (
    <Card title="Belgelerim" actions={<Link to="/belgelerim" className={styles.link}>Belgelerime git</Link>}>
      {corrections === 0 && pending === 0 ? (
        <p className={styles.empty}>İşlem bekleyen belgeniz yok.</p>
      ) : (
        <ul className={styles.statusList}>
          {corrections > 0 ? (
            <li>
              <Badge tone="warning">Düzeltme istendi</Badge> {corrections} belge için düzeltilmiş sürüm göndermeniz bekleniyor.
            </li>
          ) : null}
          {pending > 0 ? (
            <li>
              <Badge>İnceleniyor</Badge> {pending} belgeniz danışmanınızın incelemesini bekliyor.
            </li>
          ) : null}
        </ul>
      )}
    </Card>
  )
}

/** Kendisiyle paylaşılan son notlar; tamamı sayfalı pencerede. */
function SharedNotesCard({ notes, total }: { notes: SharedNote[]; total: number }) {
  const [showAll, setShowAll] = useState(false)
  return (
    <Card
      title="Görüşme notları"
      actions={
        total > 0 ? (
          <button type="button" className={styles.linkButton} onClick={() => setShowAll(true)}>
            Tüm notlar ({total})
          </button>
        ) : null
      }
    >
      {notes.length === 0 ? (
        <p className={styles.empty}>Danışmanınızın sizinle paylaştığı bir görüşme notu yok.</p>
      ) : (
        <ul className={styles.noteList}>
          {notes.map((note) => (
            <SharedNoteEntry key={note.id} note={note} />
          ))}
        </ul>
      )}
      <p className={styles.note}>Yalnızca danışmanınızın sizinle paylaştığı notlar görünür.</p>
      {showAll ? <SharedNotesDialog onClose={() => setShowAll(false)} /> : null}
    </Card>
  )
}
