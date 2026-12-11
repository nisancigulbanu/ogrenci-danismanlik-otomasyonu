import { useQuery } from '@tanstack/react-query'
import { Lock, Plus, X } from 'lucide-react'
import { useId, useState } from 'react'
import { studentsApi } from '../../api/students'
import type { FilterField, StudentFilterCatalog } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Button } from '../../components/Button'
import { Checkbox } from '../../components/Checkbox'
import { Dialog } from '../../components/Dialog'
import { Select } from '../../components/Select'
import { TextField } from '../../components/TextField'
import fieldStyles from '../../components/TextField.module.css'
import {
  buildCondition,
  conditionLabel,
  draftFromCondition,
  emptyDraft,
  groupFields,
  parseCondition,
  type ConditionDraft,
} from '../../lib/customFilter'
import styles from './StudentListPage.module.css'

/**
 * Özel (dinamik) filtre (8.3): "+ Koşul ekle" ile alan → işlem → değer; her koşul kaldırılabilir bir etiket olur
 * ("GANO > 3,30 ×"), etikete tıklayınca düzenlenir. Koşullar hazır filtrelerle birlikte, hepsi sağlanacak şekilde (VE)
 * uygulanır. Alanlar sunucudan gelir; yetki ve doğrulama sunucudadır.
 */
export function CustomFilter({ conditions, onChange }: { conditions: string[]; onChange: (next: string[]) => void }) {
  const catalog = useQuery({ queryKey: ['student-filter-fields'], queryFn: studentsApi.filterFields, staleTime: Infinity })
  // null: kapalı; -1: yeni koşul; 0..: düzenlenen koşulun sırası
  const [editing, setEditing] = useState<number | null>(null)
  const max = catalog.data?.maxConditions ?? 10
  const headingId = useId()

  return (
    <div className={styles.custom} role="group" aria-labelledby={headingId}>
      <div className={styles.customHeader}>
        <div>
          <h2 id={headingId} className={styles.customTitle}>
            Özel filtre
          </h2>
          <p className={styles.customHint}>Alan, işlem ve değer seçerek koşul ekleyin; tüm koşullar birlikte uygulanır.</p>
        </div>
        <div className={styles.customActions}>
          {conditions.length > 0 ? (
            <button type="button" className={styles.linkButton} onClick={() => onChange([])}>
              Tümünü temizle
            </button>
          ) : null}
          <Button variant="secondary" onClick={() => setEditing(-1)} disabled={!catalog.data || conditions.length >= max}>
            <Plus size={16} aria-hidden="true" /> Koşul ekle
          </Button>
        </div>
      </div>
      {catalog.isError ? <Alert>Filtre alanları yüklenemedi.</Alert> : null}
      {conditions.length >= max ? <p className={styles.customHint}>En fazla {max} koşul eklenebilir.</p> : null}
      {conditions.length > 0 ? (
        <ul className={styles.chips} aria-label="Özel filtre koşulları">
          {conditions.map((raw, index) => {
            const label = conditionLabel(raw, catalog.data)
            return (
              <li key={`${raw}-${index}`} className={styles.conditionChip}>
                <button type="button" className={styles.conditionText} onClick={() => setEditing(index)} disabled={!catalog.data}>
                  {label}
                  <span className="visually-hidden"> (düzenle)</span>
                </button>
                <button
                  type="button"
                  className={styles.conditionRemove}
                  aria-label={`Koşulu kaldır: ${label}`}
                  onClick={() => onChange(conditions.filter((_, i) => i !== index))}
                >
                  <X size={14} aria-hidden="true" />
                </button>
              </li>
            )
          })}
        </ul>
      ) : null}

      {editing !== null && catalog.data ? (
        <ConditionDialog
          catalog={catalog.data}
          initial={editing >= 0 ? (parseCondition(conditions[editing], catalog.data) ?? undefined) : undefined}
          onClose={() => setEditing(null)}
          onSave={(raw) => {
            onChange(editing >= 0 ? conditions.map((c, i) => (i === editing ? raw : c)) : [...conditions, raw])
            setEditing(null)
          }}
        />
      ) : null}
    </div>
  )
}

/** Koşul penceresi: alan (gruplu, aramalı) → işlem → türe göre değer kutusu. */
function ConditionDialog({
  catalog,
  initial,
  onClose,
  onSave,
}: {
  catalog: StudentFilterCatalog
  initial?: ReturnType<typeof parseCondition>
  onClose: () => void
  onSave: (raw: string) => void
}) {
  const [draft, setDraft] = useState<ConditionDraft>(initial ? draftFromCondition(initial) : emptyDraft(undefined))
  const [fieldSearch, setFieldSearch] = useState('')
  const [error, setError] = useState<string>()
  const fieldSelectId = useId()
  const field = catalog.fields.find((f) => f.key === draft.field)

  const term = fieldSearch.trim().toLocaleLowerCase('tr-TR')
  const visible = catalog.fields.filter((f) => !term || f.label.toLocaleLowerCase('tr-TR').includes(term) || f.key === draft.field)
  const change = (changes: Partial<ConditionDraft>) => {
    setDraft((d) => ({ ...d, ...changes }))
    setError(undefined)
  }

  const save = () => {
    const result = buildCondition(draft, catalog)
    if (result.error) setError(result.error)
    else onSave(result.raw!)
  }

  return (
    <Dialog title={initial ? 'Koşulu düzenle' : 'Koşul ekle'} onClose={onClose} size="small" closeOnBackdrop={false}>
      <form
        className={styles.conditionForm}
        onSubmit={(e) => {
          e.preventDefault()
          save()
        }}
        noValidate
      >
        <TextField label="Alan ara" placeholder="ör. yaş, gelir, GANO" value={fieldSearch} onChange={(e) => setFieldSearch(e.target.value)} />
        <div className={fieldStyles.field}>
          <label htmlFor={fieldSelectId} className={fieldStyles.label}>
            Alan
          </label>
          <select
            id={fieldSelectId}
            className={fieldStyles.input}
            value={draft.field}
            onChange={(e) => {
              setDraft(emptyDraft(catalog.fields.find((f) => f.key === e.target.value)))
              setError(undefined)
            }}
          >
            <option value="">{visible.length === 0 ? 'Eşleşen alan yok' : 'Seçiniz'}</option>
            {groupFields(visible).map((g) => (
              <optgroup key={g.group} label={g.group}>
                {g.fields.map((f) => (
                  <option key={f.key} value={f.key}>
                    {f.isObis ? `${f.label} (OBS)` : f.label}
                  </option>
                ))}
              </optgroup>
            ))}
          </select>
        </div>
        {field?.isObis ? (
          <p className={styles.obsNote}>
            <Lock size={13} aria-hidden="true" /> OBS'den gelen salt okunur bilgi
          </p>
        ) : null}

        {field ? (
          <>
            <Select
              label="İşlem"
              options={field.operators.map((op) => ({ value: op, label: catalog.operators.find((o) => o.key === op)?.label ?? op }))}
              value={draft.op}
              onChange={(e) => change({ op: e.target.value })}
            />
            <ValueInput field={field} draft={draft} change={change} />
          </>
        ) : null}

        {error ? <Alert>{error}</Alert> : null}
        <div className={styles.conditionButtons}>
          <Button variant="secondary" type="button" onClick={onClose}>
            Vazgeç
          </Button>
          <Button type="submit" disabled={!field}>
            {initial ? 'Kaydet' : 'Ekle'}
          </Button>
        </div>
      </form>
    </Dialog>
  )
}

/** Değer kutusu türe göre: sayı / tarih (aralıkta iki kutu), evet/hayır, çoklu seçim (uzun listede arama). */
function ValueInput({ field, draft, change }: { field: FilterField; draft: ConditionDraft; change: (c: Partial<ConditionDraft>) => void }) {
  const [optionSearch, setOptionSearch] = useState('')
  if (draft.op === 'empty') return <p className={styles.customHint}>Bu alanı boş bırakmış (ya da formu olmayan) öğrenciler.</p>

  if (draft.op === 'in' || draft.op === 'nin') {
    const options = field.options ?? []
    const term = optionSearch.trim().toLocaleLowerCase('tr-TR')
    const shown = options.filter((o) => !term || o.label.toLocaleLowerCase('tr-TR').includes(term))
    const toggle = (value: string, on: boolean) =>
      change({ choices: on ? [...draft.choices, value] : draft.choices.filter((v) => v !== value) })
    return (
      <div className={styles.choiceBox}>
        {options.length > 12 ? (
          <TextField label="Seçenek ara" value={optionSearch} onChange={(e) => setOptionSearch(e.target.value)} />
        ) : null}
        <div role="group" aria-label={`${field.label} seçenekleri`} className={styles.choiceList}>
          {shown.map((o) => (
            <Checkbox key={o.value} label={o.label} checked={draft.choices.includes(o.value)} onChange={(e) => toggle(o.value, e.target.checked)} />
          ))}
        </div>
        <p className={styles.customHint}>{draft.choices.length} seçili</p>
      </div>
    )
  }

  if (field.type === 'Boolean') {
    return (
      <Select
        label="Değer"
        options={(field.options ?? []).map((o) => ({ value: o.value, label: o.label }))}
        value={draft.value}
        onChange={(e) => change({ value: e.target.value })}
      />
    )
  }

  const isDate = field.type === 'Date'
  const unit = field.unit ? ` (${field.unit})` : ''
  const inputProps = isDate ? { type: 'date' } : { inputMode: field.decimals > 0 ? ('decimal' as const) : ('numeric' as const) }
  const placeholder = isDate ? undefined : field.decimals > 0 && !field.unit ? 'ör. 3,30' : undefined
  if (draft.op === 'between') {
    return (
      <div className={styles.betweenRow}>
        <TextField label={`En az${unit}`} {...inputProps} placeholder={placeholder} value={draft.value} onChange={(e) => change({ value: e.target.value })} />
        <TextField label={`En çok${unit}`} {...inputProps} placeholder={placeholder} value={draft.value2} onChange={(e) => change({ value2: e.target.value })} />
      </div>
    )
  }
  return <TextField label={`Değer${unit}`} {...inputProps} placeholder={placeholder} value={draft.value} onChange={(e) => change({ value: e.target.value })} />
}
