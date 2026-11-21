import { withAblative } from '../lib/format'
import styles from './Pagination.module.css'

interface PaginationProps {
  page: number
  pageSize: number
  totalCount: number
  itemLabel: string
  onPageChange: (page: number) => void
}

/** "42 öğrenciden 1–8 gösteriliyor" + sayfa numaraları + Sonraki (tasarım: öğrenci listesi). */
export function Pagination({ page, pageSize, totalCount, itemLabel, onPageChange }: PaginationProps) {
  const pageCount = Math.max(1, Math.ceil(totalCount / pageSize))
  const first = totalCount === 0 ? 0 : (page - 1) * pageSize + 1
  const last = Math.min(page * pageSize, totalCount)
  const pages = visiblePages(page, pageCount)

  return (
    <nav className={styles.pagination} aria-label="Sayfalar">
      <p className={styles.summary}>
        {totalCount} {withAblative(itemLabel)} {first}–{last} gösteriliyor
      </p>
      {pageCount > 1 ? (
        <div className={styles.buttons}>
          {page > 1 ? (
            <button type="button" className={styles.button} onClick={() => onPageChange(page - 1)}>
              Önceki
            </button>
          ) : null}
          {pages.map((p, i) =>
            p === null ? (
              <span key={`gap-${i}`} className={styles.gap}>
                …
              </span>
            ) : (
              <button
                key={p}
                type="button"
                className={`${styles.button} ${p === page ? styles.current : ''}`}
                aria-current={p === page ? 'page' : undefined}
                aria-label={`Sayfa ${p}`}
                onClick={() => onPageChange(p)}
              >
                {p}
              </button>
            ),
          )}
          {page < pageCount ? (
            <button type="button" className={styles.button} onClick={() => onPageChange(page + 1)}>
              Sonraki
            </button>
          ) : null}
        </div>
      ) : null}
    </nav>
  )
}

/** İlk, son ve çevresindeki sayfalar; aradakiler "…" ile kısaltılır. */
function visiblePages(page: number, pageCount: number): (number | null)[] {
  const result: (number | null)[] = []
  for (let p = 1; p <= pageCount; p++) {
    if (p === 1 || p === pageCount || Math.abs(p - page) <= 1) {
      result.push(p)
    } else if (result[result.length - 1] !== null) {
      result.push(null)
    }
  }
  return result
}
