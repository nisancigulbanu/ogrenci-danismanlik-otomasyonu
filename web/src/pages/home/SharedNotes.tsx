import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { meetingNotesApi } from '../../api/meetingNotes'
import type { SharedNote } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Badge } from '../../components/Badge'
import { Dialog } from '../../components/Dialog'
import { Pagination } from '../../components/Pagination'
import { Spinner } from '../../components/Spinner'
import { appointmentTopicLabel, formatDate, meetingTypeLabels } from '../../lib/format'
import { errorText } from '../appointments/useAppointmentMutation'
import styles from './StudentHomePage.module.css'

const PAGE_SIZE = 10

/** Paylaşılan bir not: tarih, tür, konu, özet, karar ve sonraki adım, yazan danışman. */
export function SharedNoteEntry({ note }: { note: SharedNote }) {
  return (
    <li className={styles.noteEntry}>
      <p className={styles.noteMeta}>
        <time className={styles.noteDate} dateTime={note.meetingDate}>
          {formatDate(note.meetingDate)}
        </time>
        <span aria-hidden="true">·</span>
        <span>{meetingTypeLabels[note.meetingType]}</span>
        <Badge tone="info">{appointmentTopicLabel(note)}</Badge>
      </p>
      <p className={styles.noteSummary}>{note.summary}</p>
      {note.decision ? (
        <p className={styles.noteDetail}>
          <span className={styles.noteLabel}>Alınan karar:</span> {note.decision}
        </p>
      ) : null}
      {note.nextStep ? (
        <p className={styles.noteDetail}>
          <span className={styles.noteLabel}>Sonraki adım:</span> {note.nextStep}
        </p>
      ) : null}
      <p className={styles.noteAuthor}>{note.advisorName}</p>
    </li>
  )
}

/** Paylaşılan notların tamamı (sayfalı). Öğrenciye özel uç noktadan gelir; takip ve uyarı bilgisi içermez. */
export function SharedNotesDialog({ onClose }: { onClose: () => void }) {
  const [page, setPage] = useState(1)
  const query = useQuery({ queryKey: ['shared-notes', page], queryFn: () => meetingNotesApi.listMine(page, PAGE_SIZE) })

  return (
    <Dialog title="Görüşme notları" onClose={onClose}>
      {query.isError ? (
        <Alert>{errorText(query.error, 'Görüşme notları yüklenemedi.')}</Alert>
      ) : query.isPending ? (
        <Spinner label="Görüşme notları yükleniyor" />
      ) : query.data.items.length === 0 ? (
        <p className={styles.empty}>Danışmanınızın sizinle paylaştığı bir görüşme notu yok.</p>
      ) : (
        <>
          <ul className={styles.noteList}>
            {query.data.items.map((note) => (
              <SharedNoteEntry key={note.id} note={note} />
            ))}
          </ul>
          <Pagination page={page} pageSize={PAGE_SIZE} totalCount={query.data.totalCount} itemLabel="not" onPageChange={setPage} />
        </>
      )}
    </Dialog>
  )
}
