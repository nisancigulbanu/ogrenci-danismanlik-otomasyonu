import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { RefreshCw } from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import { syncApi } from '../../api/sync'
import type { SyncRunItem } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Badge } from '../../components/Badge'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { PageHeader } from '../../components/PageHeader'
import { Pagination } from '../../components/Pagination'
import { Spinner } from '../../components/Spinner'
import { StatTile } from '../../components/StatTile'
import tableStyles from '../../components/Table.module.css'
import { formatDateTimeWithYear } from '../../lib/format'
import { SYNC_POLL_MS, syncDuration, syncSourceLabel, syncTriggerLabels } from '../../lib/sync'
import { errorText } from '../appointments/useAppointmentMutation'
import styles from './SyncPage.module.css'

const PAGE_SIZE = 20

/**
 * OBİS senkronizasyonu (sistem yöneticisi; rapor Bölüm 4 ve 8.6). Durum, gece görevi, "Şimdi çalıştır" ve çalışma geçmişi.
 * Çalışma sürerken durum 3 sn'de bir sorulur; bitince geçmiş yenilenir. Öğrenci verisi gösterilmez.
 */
export function SyncPage() {
  const queryClient = useQueryClient()
  const [page, setPage] = useState(1)
  const status = useQuery({
    queryKey: ['sync', 'status'],
    queryFn: syncApi.status,
    refetchInterval: (query) => (query.state.data?.isRunning ? SYNC_POLL_MS : false),
  })
  const runs = useQuery({ queryKey: ['sync', 'runs', page], queryFn: () => syncApi.runs(page, PAGE_SIZE) })
  const run = useMutation({
    mutationFn: syncApi.run,
    onSuccess: (data) => queryClient.setQueryData(['sync', 'status'], data),
  })

  // Çalışma bitince (çalışıyor → boşta) geçmiş ve durum yenilenir
  const isRunning = status.data?.isRunning ?? false
  const wasRunning = useRef(false)
  useEffect(() => {
    if (wasRunning.current && !isRunning) void queryClient.invalidateQueries({ queryKey: ['sync'] })
    wasRunning.current = isRunning
  }, [isRunning, queryClient])

  const runButton = (
    <Button onClick={() => run.mutate()} disabled={isRunning || status.isPending} loading={run.isPending}>
      <RefreshCw size={16} aria-hidden="true" className={isRunning ? styles.spin : undefined} />
      {isRunning ? 'Çalışıyor…' : 'Şimdi çalıştır'}
    </Button>
  )

  return (
    <div className={styles.layout}>
      <PageHeader
        title="OBİS senkronizasyonu"
        description="Öğrenci, ders, devamsızlık ve danışman verisi OBİS'ten okunur; OBİS'e hiçbir zaman yazılmaz."
        actions={runButton}
      />

      {run.isError ? <Alert>{errorText(run.error, 'Senkronizasyon başlatılamadı.')}</Alert> : null}
      {isRunning ? (
        <Alert variant="info">Senkronizasyon çalışıyor. Bitince geçmiş kendiliğinden yenilenir.</Alert>
      ) : null}

      {status.isPending ? (
        <Spinner label="Durum yükleniyor" />
      ) : status.isError ? (
        <Alert>{errorText(status.error, 'Durum yüklenemedi.')}</Alert>
      ) : (
        <div className={styles.tiles}>
          <StatTile
            label="Son başarılı güncelleme"
            value={status.data.lastSucceededAt ? formatDateTimeWithYear(status.data.lastSucceededAt) : 'Henüz yok'}
            warning={status.data.lastSucceeded === false}
            warningText="son çalışma başarısız"
          />
          <StatTile
            label="Sonraki gece çalışması"
            value={
              !status.data.scheduleEnabled
                ? 'Gece görevi kapalı'
                : status.data.nextScheduledAt
                  ? formatDateTimeWithYear(status.data.nextScheduledAt)
                  : 'Hesaplanıyor'
            }
          />
          <StatTile label="Veri kaynağı" value={syncSourceLabel(status.data.source)} />
        </div>
      )}
      {status.data?.lastSucceeded === false ? (
        <Alert>Son çalışma başarısız oldu; mevcut veri korundu. Ayrıntı aşağıdaki geçmişte.</Alert>
      ) : null}

      <Card title="Çalışma geçmişi">
        {runs.isPending ? (
          <Spinner label="Geçmiş yükleniyor" />
        ) : runs.isError ? (
          <Alert>{errorText(runs.error, 'Geçmiş yüklenemedi.')}</Alert>
        ) : runs.data.items.length === 0 ? (
          <p className={styles.muted}>Henüz çalışma yok.</p>
        ) : (
          <>
            <div className={tableStyles.scroll}>
              <table className={tableStyles.table}>
                <thead>
                  <tr>
                    <th scope="col">Başlangıç</th>
                    <th scope="col">Tetikleyen</th>
                    <th scope="col">Sonuç</th>
                    <th scope="col">Eklenen</th>
                    <th scope="col">Güncellenen</th>
                    <th scope="col">Pasife alınan</th>
                    <th scope="col">Süre</th>
                  </tr>
                </thead>
                <tbody>
                  {runs.data.items.map((item) => (
                    <RunRow key={item.id} item={item} />
                  ))}
                </tbody>
              </table>
            </div>
            <Pagination
              page={runs.data.page}
              pageSize={runs.data.pageSize}
              totalCount={runs.data.totalCount}
              itemLabel="çalışma"
              onPageChange={setPage}
            />
          </>
        )}
      </Card>
    </div>
  )
}

function RunRow({ item }: { item: SyncRunItem }) {
  return (
    <tr>
      <td className={`${tableStyles.strong} ${styles.nowrap}`}>{formatDateTimeWithYear(item.startedAt)}</td>
      <td className={styles.nowrap}>{syncTriggerLabels[item.trigger]}</td>
      <td>
        <Badge tone={item.succeeded ? 'success' : 'warning'}>{item.succeeded ? 'Başarılı' : 'Başarısız'}</Badge>
        {item.errorMessage ? <div className={styles.error}>{item.errorMessage}</div> : null}
      </td>
      <td>{item.succeeded ? item.inserted : '—'}</td>
      <td>{item.succeeded ? item.updated : '—'}</td>
      <td>{item.succeeded ? item.deactivated : '—'}</td>
      <td className={styles.nowrap}>{syncDuration(item)}</td>
    </tr>
  )
}
