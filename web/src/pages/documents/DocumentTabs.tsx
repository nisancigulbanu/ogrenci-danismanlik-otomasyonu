import { useQuery } from '@tanstack/react-query'
import { documentsApi } from '../../api/documents'
import { Select } from '../../components/Select'
import styles from './Documents.module.css'

export type DocumentTab = 'current' | 'archive'

/**
 * "Bu dönem" / "Arşiv" sekmeleri (8.6). Arşiv otomatiktir: geçmiş dönemlerin işi bitmiş belgeleri arşivde salt okunur
 * görünür; bekleyen ve düzeltme beklenen belgeler iş bitene kadar "Bu dönem"de kalır.
 */
export function DocumentTabs({ value, onChange }: { value: DocumentTab; onChange: (tab: DocumentTab) => void }) {
  const tabs: { id: DocumentTab; label: string }[] = [
    { id: 'current', label: 'Bu dönem' },
    { id: 'archive', label: 'Arşiv' },
  ]
  return (
    <div className={styles.tabs} role="tablist" aria-label="Belge dönemi">
      {tabs.map((tab) => (
        <button
          key={tab.id}
          type="button"
          role="tab"
          aria-selected={value === tab.id}
          className={`${styles.tab} ${value === tab.id ? styles.tabActive : ''}`}
          onClick={() => onChange(tab.id)}
        >
          {tab.label}
        </button>
      ))}
    </div>
  )
}

/** Arşivde belgesi olan geçmiş dönemler; değer "2025-2026|Fall", boş = tüm geçmiş dönemler. */
export function ArchiveTermSelect({ value, onChange, studentId }: { value: string; onChange: (value: string) => void; studentId?: number }) {
  const terms = useQuery({ queryKey: ['documents', 'archive-terms', studentId ?? 'all'], queryFn: () => documentsApi.archiveTerms(studentId) })
  return (
    <div className={styles.filterRow}>
      <Select
        label="Dönem"
        value={value}
        onChange={(e) => onChange(e.target.value)}
        disabled={!terms.data || terms.data.length === 0}
        options={[
          { value: '', label: 'Tüm geçmiş dönemler' },
          ...(terms.data ?? []).map((t) => ({ value: `${t.academicYear}|${t.season}`, label: t.label })),
        ]}
      />
    </div>
  )
}
