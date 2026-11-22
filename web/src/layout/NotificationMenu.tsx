import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Bell } from 'lucide-react'
import { useEffect, useId, useRef, useState } from 'react'
import { Link, useNavigate } from 'react-router'
import { notificationsApi } from '../api/notifications'
import type { NotificationItem } from '../api/types'
import { Spinner } from '../components/Spinner'
import { badgeCount, formatNotificationTime } from '../lib/notifications'
import styles from './NotificationMenu.module.css'
import { useNotificationSummary, useSyncSummaryWithList } from './useNotificationSummary'

/**
 * Üst bardaki zil: okunmamış sayısı rozeti ve son 10 bildirimin açılır listesi.
 * Bildirime tıklanınca okundu işaretlenir ve ilgili sayfaya gidilir. Esc ve dışarı tıklama kapatır, odak zile döner.
 */
export function NotificationMenu() {
  const [open, setOpen] = useState(false)
  const panelId = useId()
  const rootRef = useRef<HTMLDivElement>(null)
  const buttonRef = useRef<HTMLButtonElement>(null)
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const summary = useNotificationSummary()
  const list = useQuery({ queryKey: ['notifications', 'menu'], queryFn: () => notificationsApi.list(false, 1, 10), enabled: open })
  useSyncSummaryWithList(list.dataUpdatedAt)

  const refresh = () => queryClient.invalidateQueries({ queryKey: ['notifications'] })
  const markRead = useMutation({ mutationFn: notificationsApi.markRead, onSuccess: refresh })
  const markAllRead = useMutation({ mutationFn: notificationsApi.markAllRead, onSuccess: refresh })

  useEffect(() => {
    if (!open) return
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        setOpen(false)
        buttonRef.current?.focus()
      }
    }
    const onPointerDown = (event: PointerEvent) => {
      if (!rootRef.current?.contains(event.target as Node)) setOpen(false)
    }
    document.addEventListener('keydown', onKeyDown)
    document.addEventListener('pointerdown', onPointerDown)
    return () => {
      document.removeEventListener('keydown', onKeyDown)
      document.removeEventListener('pointerdown', onPointerDown)
    }
  }, [open])

  const unread = summary.data?.unreadCount ?? 0

  const openNotification = (item: NotificationItem) => {
    setOpen(false)
    if (!item.isRead) markRead.mutate(item.id)
    void navigate(item.link)
  }

  return (
    <div className={styles.root} ref={rootRef}>
      <button
        ref={buttonRef}
        type="button"
        className={styles.bell}
        aria-label={unread > 0 ? `Bildirimler, ${unread} okunmamış` : 'Bildirimler'}
        aria-expanded={open}
        aria-controls={panelId}
        onClick={() => setOpen((value) => !value)}
      >
        <Bell size={20} aria-hidden="true" />
        {unread > 0 ? (
          <span className={styles.count} aria-hidden="true">
            {badgeCount(unread)}
          </span>
        ) : null}
      </button>

      {open ? (
        <div id={panelId} className={styles.panel} role="region" aria-label="Bildirimler">
          <div className={styles.panelHeader}>
            <span className={styles.panelTitle}>Bildirimler</span>
            {unread > 0 ? (
              <button type="button" className={styles.textButton} onClick={() => markAllRead.mutate()} disabled={markAllRead.isPending}>
                Tümünü okundu işaretle
              </button>
            ) : null}
          </div>
          {list.isPending ? (
            <Spinner label="Bildirimler yükleniyor" />
          ) : list.isError ? (
            <p className={styles.empty}>Bildirimler yüklenemedi.</p>
          ) : list.data.items.length === 0 ? (
            <p className={styles.empty}>Bildiriminiz yok.</p>
          ) : (
            <ul className={styles.list}>
              {list.data.items.map((item) => (
                <li key={item.id}>
                  <button
                    type="button"
                    className={`${styles.item} ${item.isRead ? '' : styles.unread}`}
                    onClick={() => openNotification(item)}
                  >
                    <span className={styles.itemTop}>
                      <span className={styles.itemTitle}>{item.title}</span>
                      {item.isRead ? null : <span className={styles.newBadge}>Yeni</span>}
                    </span>
                    <span className={styles.itemBody}>{item.body}</span>
                    <span className={styles.itemTime}>{formatNotificationTime(item.updatedAt)}</span>
                  </button>
                </li>
              ))}
            </ul>
          )}
          <Link to="/bildirimler" className={styles.allLink} onClick={() => setOpen(false)}>
            Tümünü gör
          </Link>
        </div>
      ) : null}
    </div>
  )
}
