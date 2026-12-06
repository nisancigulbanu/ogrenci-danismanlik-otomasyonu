import { useQuery } from '@tanstack/react-query'
import { Lock, X } from 'lucide-react-native'
import { useState } from 'react'
import { Pressable, ScrollView, StyleSheet, View } from 'react-native'
import { studentsApi } from '../../api/students'
import type { FilterField, StudentFilterCatalog } from '../../api/types'
import {
  buildCondition,
  conditionLabel,
  draftFromCondition,
  emptyDraft,
  groupFields,
  parseCondition,
  type ConditionDraft,
  type ParsedCondition,
} from '../../lib/customFilter'
import { colors, fontSizes, radii, spacing } from '../../theme'
import { Checkbox, ChipGroup, DateField, Dialog, DialogActions, LinkButton } from '../kit'
import { Alert, AppText, Button, TextField } from '../ui'

/**
 * Özel (dinamik) filtre (8.3; web'deki CustomFilter). "+ Koşul ekle" ile pencerede sırayla alan (aramalı, gruplu
 * liste), işlem ve değer seçilir; koşullar listenin üstünde etiket olur, dokununca düzenlenir, × kaldırır. Hepsi
 * sağlanmalı (VE). expanded=false iken (filtre paneli kapalı) yalnızca etiketler görünür.
 */
export function CustomFilter({
  conditions,
  onChange,
  expanded,
}: {
  conditions: string[]
  onChange: (next: string[]) => void
  expanded: boolean
}) {
  const catalog = useQuery({
    queryKey: ['student-filter-fields'],
    queryFn: studentsApi.filterFields,
    staleTime: Infinity,
    enabled: expanded || conditions.length > 0,
  })
  // null: kapalı; -1: yeni koşul; 0..: düzenlenen koşulun sırası
  const [editing, setEditing] = useState<number | null>(null)
  const max = catalog.data?.maxConditions ?? 10
  if (!expanded && conditions.length === 0) return null

  return (
    <View style={styles.section} testID="custom-filter">
      {expanded ? (
        <>
          <AppText weight="semibold" accessibilityRole="header">
            Özel filtre
          </AppText>
          <AppText style={styles.hint}>Alan, işlem ve değer seçerek koşul ekleyin; tüm koşullar birlikte uygulanır.</AppText>
          {catalog.isError ? <Alert>Filtre alanları yüklenemedi.</Alert> : null}
        </>
      ) : null}
      {conditions.length > 0 ? (
        <View style={styles.chips} accessibilityLabel="Özel filtre koşulları">
          {conditions.map((raw, index) => {
            const label = conditionLabel(raw, catalog.data)
            return (
              <View key={`${raw}-${index}`} style={styles.chip}>
                <Pressable
                  accessibilityRole="button"
                  accessibilityLabel={`Koşulu düzenle: ${label}`}
                  disabled={!catalog.data}
                  onPress={() => setEditing(index)}
                  style={styles.chipText}
                >
                  <AppText weight="medium" style={styles.chipLabel}>
                    {label}
                  </AppText>
                </Pressable>
                <Pressable
                  accessibilityRole="button"
                  accessibilityLabel={`Koşulu kaldır: ${label}`}
                  hitSlop={8}
                  onPress={() => onChange(conditions.filter((_, i) => i !== index))}
                  style={styles.chipRemove}
                >
                  <X size={16} color={colors.primary} />
                </Pressable>
              </View>
            )
          })}
        </View>
      ) : null}
      {expanded ? (
        <View style={styles.actions}>
          <Button
            title="+ Koşul ekle"
            variant="secondary"
            small
            disabled={!catalog.data || conditions.length >= max}
            onPress={() => setEditing(-1)}
          />
          {conditions.length > 0 ? <LinkButton title="Koşulları temizle" onPress={() => onChange([])} /> : null}
        </View>
      ) : null}
      {expanded && conditions.length >= max ? <AppText style={styles.hint}>En fazla {max} koşul eklenebilir.</AppText> : null}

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
    </View>
  )
}

/** Koşul penceresi: önce alan (aramalı, gruplu liste), sonra işlem ve türe göre değer. */
function ConditionDialog({
  catalog,
  initial,
  onClose,
  onSave,
}: {
  catalog: StudentFilterCatalog
  initial?: ParsedCondition
  onClose: () => void
  onSave: (raw: string) => void
}) {
  const [draft, setDraft] = useState<ConditionDraft>(initial ? draftFromCondition(initial) : emptyDraft(undefined))
  const [fieldSearch, setFieldSearch] = useState('')
  const [error, setError] = useState<string>()
  const field = catalog.fields.find((f) => f.key === draft.field)
  const change = (changes: Partial<ConditionDraft>) => {
    setDraft((d) => ({ ...d, ...changes }))
    setError(undefined)
  }
  const save = () => {
    const result = buildCondition(draft, catalog)
    if (result.error) setError(result.error)
    else onSave(result.raw!)
  }

  const term = fieldSearch.trim().toLocaleLowerCase('tr-TR')
  const visible = catalog.fields.filter((f) => !term || f.label.toLocaleLowerCase('tr-TR').includes(term))

  return (
    <Dialog title={initial ? 'Koşulu düzenle' : 'Koşul ekle'} onClose={onClose}>
      <ScrollView style={styles.dialogBody} keyboardShouldPersistTaps="handled" nestedScrollEnabled>
        <View style={styles.form}>
          {field ? (
            <View style={styles.selectedField}>
              <AppText style={styles.flex}>
                <AppText weight="semibold">Alan: </AppText>
                {field.label}
              </AppText>
              <LinkButton title="Değiştir" accessibilityLabel="Alanı değiştir" onPress={() => change({ ...emptyDraft(undefined) })} />
            </View>
          ) : (
            <>
              <TextField label="Alan ara" placeholder="ör. yaş, gelir, GANO" value={fieldSearch} onChangeText={setFieldSearch} autoCorrect={false} />
              <View accessibilityLabel="Filtre alanları" style={styles.fieldList}>
                {visible.length === 0 ? <AppText style={styles.hint}>Eşleşen alan yok.</AppText> : null}
                {groupFields(visible).map((g) => (
                  <View key={g.group} style={styles.group}>
                    <AppText weight="semibold" style={styles.groupTitle}>
                      {g.group}
                    </AppText>
                    {g.fields.map((f) => (
                      <Pressable
                        key={f.key}
                        accessibilityRole="button"
                        accessibilityLabel={f.isObis ? `${f.label} (OBS)` : f.label}
                        onPress={() => {
                          setDraft(emptyDraft(f))
                          setError(undefined)
                        }}
                        style={({ pressed }) => [styles.option, pressed && styles.pressed]}
                      >
                        {f.isObis ? <Lock size={13} color={colors.textMuted} /> : null}
                        <AppText>{f.label}</AppText>
                      </Pressable>
                    ))}
                  </View>
                ))}
              </View>
            </>
          )}
          {field?.isObis ? <AppText style={styles.hint}>OBS'den gelen salt okunur bilgi</AppText> : null}
          {field ? (
            <>
              <ChipGroup
                label="İşlem"
                options={field.operators.map((op) => ({ value: op, label: catalog.operators.find((o) => o.key === op)?.label ?? op }))}
                value={draft.op}
                onChange={(op) => change({ op })}
              />
              <ValueInput field={field} draft={draft} change={change} />
            </>
          ) : null}
          {error ? <Alert>{error}</Alert> : null}
        </View>
      </ScrollView>
      {field ? (
        <DialogActions confirmLabel={initial ? 'Kaydet' : 'Ekle'} onConfirm={save} onCancel={onClose} />
      ) : (
        <Button title="Vazgeç" variant="secondary" onPress={onClose} />
      )}
    </Dialog>
  )
}

/** Değer: sayı / tarih (aralıkta iki alan), evet/hayır, çoklu seçim (uzun listede arama). */
function ValueInput({ field, draft, change }: { field: FilterField; draft: ConditionDraft; change: (c: Partial<ConditionDraft>) => void }) {
  const [optionSearch, setOptionSearch] = useState('')
  if (draft.op === 'empty') return <AppText style={styles.hint}>Bu alanı boş bırakmış (ya da formu olmayan) öğrenciler.</AppText>

  if (draft.op === 'in' || draft.op === 'nin') {
    const options = field.options ?? []
    const term = optionSearch.trim().toLocaleLowerCase('tr-TR')
    const shown = options.filter((o) => !term || o.label.toLocaleLowerCase('tr-TR').includes(term))
    const toggle = (value: string, on: boolean) =>
      change({ choices: on ? [...draft.choices, value] : draft.choices.filter((v) => v !== value) })
    return (
      <View style={styles.form}>
        {options.length > 12 ? <TextField label="Seçenek ara" value={optionSearch} onChangeText={setOptionSearch} autoCorrect={false} /> : null}
        <View accessibilityLabel={`${field.label} seçenekleri`}>
          {shown.map((o) => (
            <Checkbox key={o.value} label={o.label} checked={draft.choices.includes(o.value)} onChange={(on) => toggle(o.value, on)} />
          ))}
        </View>
        <AppText style={styles.hint}>{draft.choices.length} seçili</AppText>
      </View>
    )
  }

  if (field.type === 'Boolean') {
    return (
      <ChipGroup
        label="Değer"
        options={(field.options ?? []).map((o) => ({ value: o.value, label: o.label }))}
        value={draft.value}
        onChange={(value) => change({ value })}
      />
    )
  }

  if (field.type === 'Date') {
    return draft.op === 'between' ? (
      <>
        <DateField label="En erken" quick={[]} value={draft.value} onChange={(value) => change({ value })} />
        <DateField label="En geç" quick={[]} value={draft.value2} onChange={(value2) => change({ value2 })} />
      </>
    ) : (
      <DateField label="Tarih" quick={[]} value={draft.value} onChange={(value) => change({ value })} />
    )
  }

  const unit = field.unit ? ` (${field.unit})` : ''
  const keyboard = field.decimals > 0 ? 'decimal-pad' : 'number-pad'
  const placeholder = field.decimals > 0 && !field.unit ? 'ör. 3,30' : undefined
  return draft.op === 'between' ? (
    <>
      <TextField label={`En az${unit}`} keyboardType={keyboard} placeholder={placeholder} value={draft.value} onChangeText={(value) => change({ value })} />
      <TextField label={`En çok${unit}`} keyboardType={keyboard} placeholder={placeholder} value={draft.value2} onChangeText={(value2) => change({ value2 })} />
    </>
  ) : (
    <TextField label={`Değer${unit}`} keyboardType={keyboard} placeholder={placeholder} value={draft.value} onChangeText={(value) => change({ value })} />
  )
}

const styles = StyleSheet.create({
  flex: { flex: 1 },
  section: { gap: spacing.sm },
  hint: { fontSize: fontSizes.sm, color: colors.textMuted },
  chips: { flexDirection: 'row', flexWrap: 'wrap', gap: spacing.sm },
  chip: {
    flexDirection: 'row',
    alignItems: 'center',
    borderWidth: 1,
    borderColor: colors.primary,
    borderRadius: radii.md,
    backgroundColor: colors.surface,
  },
  chipText: { paddingLeft: spacing.md, paddingVertical: spacing.sm, minHeight: 44, justifyContent: 'center' },
  chipLabel: { fontSize: fontSizes.sm, color: colors.primary },
  chipRemove: { paddingHorizontal: spacing.sm, minHeight: 44, justifyContent: 'center' },
  actions: { flexDirection: 'row', alignItems: 'center', gap: spacing.lg, flexWrap: 'wrap' },
  dialogBody: { maxHeight: 480 },
  form: { gap: spacing.md },
  selectedField: { flexDirection: 'row', alignItems: 'center', gap: spacing.sm },
  fieldList: { gap: spacing.md },
  group: { gap: 2 },
  groupTitle: { fontSize: fontSizes.sm, color: colors.textSecondary },
  option: { flexDirection: 'row', alignItems: 'center', gap: spacing.xs, minHeight: 44, paddingHorizontal: spacing.sm },
  pressed: { opacity: 0.7 },
})
