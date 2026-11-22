import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { notificationsApi } from '../../api/notifications'
import type { NotificationItem } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { PageHeader } from '../../components/PageHeader'
import { Pagination } from '../../components/Pagination'
import { Spinner } from '../../components/Spinner'
import { useSyncSummaryWithList } from '../../layout/useNotificationSummary'
import { formatNotificationTime } from '../../lib/notifications'
import { errorText } from '../appointments/useAppointmentMutation'
import styles from './NotificationsPage.module.css'

const PAGE_SIZE = 20

/** Tüm bildirimler (rapor F12). Tıklanan bildirim okundu işaretlenir ve ilgili sayfaya gidilir. */
export function NotificationsPage() {
  const [unreadOnly, setUnreadOnly] = useState(false)
  const [page, setPage] = useState(1)
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const query = useQuery({
    queryKey: ['notifications', 'page', unreadOnly, page],
    queryFn: () => notificationsApi.list(unreadOnly, page, PAGE_SIZE),
  })
  useSyncSummaryWithList(query.dataUpdatedAt)
  const refresh = () => queryClient.invalidateQueries({ queryKey: ['notifications'] })
  const markRead = useMutation({ mutationFn: notificationsApi.markRead, onSuccess: refresh })
  const markAllRead = useMutation({ mutationFn: notificationsApi.markAllRead, onSuccess: refresh })

  const open = (item: NotificationItem) => {
    if (!item.isRead) markRead.mutate(item.id)
    void navigate(item.link)
  }

  const changeFilter = (value: boolean) => {
    setUnreadOnly(value)
    setPage(1)
  }

  return (
    <>
      <PageHeader
        title="Bildirimler"
        description="Randevu, belge ve danışmanlık bildirimleriniz."
        actions={
          query.data && query.data.unreadCount > 0 ? (
            <Button variant="secondary" onClick={() => markAllRead.mutate()} loading={markAllRead.isPending}>
              Tümünü okundu işaretle
            </Button>
          ) : null
        }
      />
      <Card>
        <div className={styles.filters} role="group" aria-label="Bildirim filtresi">
          <button type="button" className={`${styles.filter} ${unreadOnly ? '' : styles.filterActive}`} aria-pressed={!unreadOnly} onClick={() => changeFilter(false)}>
            Tümü
          </button>
          <button type="button" className={`${styles.filter} ${unreadOnly ? styles.filterActive : ''}`} aria-pressed={unreadOnly} onClick={() => changeFilter(true)}>
            Okunmamış{query.data ? ` (${query.data.unreadCount})` : ''}
          </button>
        </div>

        {query.isError ? (
          <Alert>{errorText(query.error, 'Bildirimler yüklenemedi.')}</Alert>
        ) : query.isPending ? (
          <Spinner label="Bildirimler yükleniyor" />
        ) : query.data.items.length === 0 ? (
          <p className={styles.empty}>{unreadOnly ? 'Okunmamış bildiriminiz yok.' : 'Bildiriminiz yok.'}</p>
        ) : (
          <>
            <ul className={styles.list}>
              {query.data.items.map((item) => (
                <li key={item.id}>
                  <button type="button" className={`${styles.item} ${item.isRead ? '' : styles.unread}`} onClick={() => open(item)}>
                    <span className={styles.main}>
                      <span className={styles.title}>{item.title}</span>
                      <span className={styles.body}>{item.body}</span>
                    </span>
                    <span className={styles.meta}>
                      {item.isRead ? null : <span className={styles.newBadge}>Yeni</span>}
                      <span className={styles.time}>{formatNotificationTime(item.updatedAt)}</span>
                    </span>
                  </button>
                </li>
              ))}
            </ul>
            <Pagination page={page} pageSize={PAGE_SIZE} totalCount={query.data.totalCount} itemLabel="bildirim" onPageChange={setPage} />
          </>
        )}
      </Card>
    </>
  )
}
