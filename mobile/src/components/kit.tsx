import { Lock } from 'lucide-react-native'
import type { ReactNode } from 'react'
import { KeyboardAvoidingView, Modal, Platform, Pressable, StyleSheet, TextInput, View, type TextInputProps } from 'react-native'
import type { AppointmentAdvisorInfo } from '../api/types'
import { advisorFullName, calendarBoxParts, formatDateTime } from '../lib/format'
import { colors, fontSizes, fonts, radii, spacing } from '../theme'
import { AppText, Button } from './ui'

/*
 * Ekranların ortak parçaları (web'deki Card, Badge, ObsPanel, StatTile, AdvisorCard, DateBox, Dialog karşılıkları).
 * Renk ve ölçüler theme.ts'ten gelir. Renk tek başına anlam taşımaz: rozet ve durumlar her zaman metinle yazılır.
 */

/** Danışmanlık verisi: beyaz kart. title verilirse başlık (ekran okuyucuda başlık rolüyle), actions sağ üstte. */
export function Card({ title, actions, children }: { title?: string; actions?: ReactNode; children: ReactNode }) {
  return (
    <View style={styles.card}>
      {title || actions ? (
        <View style={styles.cardHeader}>
          {title ? (
            <AppText weight="semibold" style={styles.cardTitle} accessibilityRole="header">
              {title}
            </AppText>
          ) : (
            <View />
          )}
          {actions}
        </View>
      ) : null}
      {children}
    </View>
  )
}

/** OBİS'ten gelen salt okunur veri: gri zemin, kilitli "OBS" etiketi, son senkron zamanı (arayüz kuralı). */
export function ObsPanel({ title, lastSyncedAt, children }: { title: string; lastSyncedAt?: string | null; children: ReactNode }) {
  return (
    <View style={styles.obsPanel}>
      <View style={styles.cardHeader}>
        <AppText weight="semibold" style={styles.cardTitle} accessibilityRole="header">
          {title}
        </AppText>
        <ObsChip />
      </View>
      {children}
      {lastSyncedAt ? <AppText style={styles.muted}>OBS'den son güncelleme: {formatDateTime(lastSyncedAt)}</AppText> : null}
    </View>
  )
}

export function ObsChip() {
  return (
    <View style={styles.obsChip} accessibilityLabel="OBS, salt okunur">
      <Lock size={12} color={colors.textSubtle} />
      <AppText weight="semibold" style={styles.obsChipText}>
        OBS
      </AppText>
    </View>
  )
}

export type BadgeTone = 'neutral' | 'info' | 'warning' | 'success'

/** Durum rozeti: turuncu = dikkat, yeşil = olumlu; anlamı metin taşır. */
export function Badge({ tone = 'neutral', children }: { tone?: BadgeTone; children: ReactNode }) {
  return (
    <View style={[styles.badge, badgeTones[tone].box]}>
      <AppText weight="medium" style={[styles.badgeText, badgeTones[tone].text]}>
        {children}
      </AppText>
    </View>
  )
}

/** Küçük gösterge kutusu: "GANO 2.85", "AKTS 120 / 240". */
export function StatTile({ label, value, suffix }: { label: string; value: ReactNode; suffix?: string }) {
  return (
    <View style={styles.tile} accessible accessibilityLabel={`${label}: ${String(value)}${suffix ? ` ${suffix}` : ''}`}>
      <AppText style={styles.tileLabel}>{label}</AppText>
      <AppText weight="semibold" style={styles.tileValue}>
        {value}
        {suffix ? <AppText style={styles.tileSuffix}> {suffix}</AppText> : null}
      </AppText>
    </View>
  )
}

/** Öğrencinin danışman kartı (tasarım 13). Danışman bilgisi OBİS'ten gelir: gri zemin + OBS etiketi. */
export function AdvisorCard({ advisor, actions }: { advisor: AppointmentAdvisorInfo; actions?: ReactNode }) {
  return (
    <View style={styles.advisor} accessibilityLabel="Danışmanınız">
      <View style={styles.advisorTop}>
        <View style={styles.avatar}>
          <AppText weight="semibold" style={styles.avatarText}>
            {initials(`${advisor.firstName} ${advisor.lastName}`)}
          </AppText>
        </View>
        <View style={styles.flex}>
          <AppText style={styles.muted}>Danışmanınız</AppText>
          <AppText weight="semibold" style={styles.advisorName}>
            {advisorFullName(advisor)}
          </AppText>
        </View>
        <ObsChip />
      </View>
      <AppText style={styles.secondary}>
        {advisor.facultyName}, {advisor.departmentName}
      </AppText>
      <AppText style={styles.secondary}>{advisor.email}</AppText>
      {actions ? <View style={styles.actions}>{actions}</View> : null}
    </View>
  )
}

/** Takvim kutusu: "ÇAR / 28" (tasarım 4). Ekran okuyucuya tarih ayrıca yazılır. */
export function DateBox({ date }: { date: string }) {
  const { weekday, day } = calendarBoxParts(date)
  return (
    <View style={styles.dateBox} importantForAccessibility="no-hide-descendants" accessibilityElementsHidden>
      <AppText weight="semibold" style={styles.dateWeekday}>
        {weekday}
      </AppText>
      <AppText weight="semibold" style={styles.dateDay}>
        {day}
      </AppText>
    </View>
  )
}

/** Metin gibi görünen düğme (kart başlığındaki "Tümünü gör" vb.). */
export function LinkButton({ title, onPress, accessibilityLabel }: { title: string; onPress: () => void; accessibilityLabel?: string }) {
  return (
    <Pressable accessibilityRole="button" accessibilityLabel={accessibilityLabel ?? title} onPress={onPress} hitSlop={12} style={styles.link}>
      <AppText weight="medium" style={styles.linkText}>
        {title}
      </AppText>
    </Pressable>
  )
}

/** Tekli seçim (görüşme türü, konu, belge türü). Ekran okuyucuya radyo düğmesi olarak okunur. */
export function ChipGroup<T extends string>({
  label,
  options,
  value,
  onChange,
  disabled = false,
}: {
  label: string
  options: { value: T; label: string }[]
  value: T
  onChange: (value: T) => void
  disabled?: boolean
}) {
  return (
    <View style={styles.field} accessibilityRole="radiogroup" accessibilityLabel={label}>
      <AppText weight="medium" style={styles.fieldLabel}>
        {label}
      </AppText>
      <View style={styles.chips}>
        {options.map((option) => {
          const selected = option.value === value
          return (
            <Pressable
              key={option.value}
              accessibilityRole="radio"
              accessibilityState={{ selected, checked: selected, disabled }}
              accessibilityLabel={option.label}
              disabled={disabled}
              onPress={() => onChange(option.value)}
              style={[styles.chip, selected && styles.chipSelected, disabled && styles.inactive]}
            >
              <AppText weight={selected ? 'semibold' : 'regular'} style={selected ? styles.chipTextSelected : styles.chipText}>
                {option.label}
              </AppText>
            </Pressable>
          )
        })}
      </View>
    </View>
  )
}

/** Çok satırlı metin alanı; kalan karakter sayısı gösterilir. */
export function TextArea({
  label,
  error,
  maxLength,
  value,
  ...props
}: TextInputProps & { label: string; error?: string; maxLength: number; value: string }) {
  return (
    <View style={styles.field}>
      <AppText weight="medium" style={styles.fieldLabel}>
        {label}
      </AppText>
      <TextInput
        accessibilityLabel={label}
        multiline
        textAlignVertical="top"
        maxLength={maxLength}
        value={value}
        placeholderTextColor={colors.textMuted}
        style={[styles.textArea, error ? styles.inputError : null]}
        {...props}
      />
      <View style={styles.fieldFooter}>
        {error ? <AppText style={styles.fieldError}>{error}</AppText> : <View />}
        <AppText style={styles.muted}>
          {value.length} / {maxLength}
        </AppText>
      </View>
    </View>
  )
}

/** Yükleme ilerlemesi (0–100). */
export function ProgressBar({ percent, label }: { percent: number; label: string }) {
  return (
    <View
      style={styles.progressTrack}
      accessibilityRole="progressbar"
      accessibilityLabel={label}
      accessibilityValue={{ min: 0, max: 100, now: percent }}
    >
      <View style={[styles.progressBar, { width: `${Math.min(100, Math.max(0, percent))}%` }]} />
    </View>
  )
}

/**
 * Onay penceresi (web'deki Dialog). Arka plana dokunmak kapatmaz; yalnızca "Vazgeç" ve Android geri tuşu kapatır.
 * İçerik form olabilir; klavye açılınca kaydırılır.
 */
export function Dialog({ title, onClose, children }: { title: string; onClose: () => void; children: ReactNode }) {
  return (
    <Modal transparent animationType="fade" onRequestClose={onClose} statusBarTranslucent>
      <KeyboardAvoidingView style={styles.backdrop} behavior={Platform.OS === 'ios' ? 'padding' : undefined}>
        <View style={styles.dialog} accessibilityViewIsModal>
          <AppText weight="semibold" style={styles.dialogTitle} accessibilityRole="header">
            {title}
          </AppText>
          {children}
        </View>
      </KeyboardAvoidingView>
    </Modal>
  )
}

/** Pencerenin alt düğmeleri: "Vazgeç" + onay. */
export function DialogActions({
  confirmLabel,
  onConfirm,
  onCancel,
  loading,
}: {
  confirmLabel: string
  onConfirm: () => void
  onCancel: () => void
  loading?: boolean
}) {
  return (
    <View style={styles.dialogActions}>
      <View style={styles.flex}>
        <Button title="Vazgeç" variant="secondary" onPress={onCancel} disabled={loading} />
      </View>
      <View style={styles.flex}>
        <Button title={confirmLabel} onPress={onConfirm} loading={loading} />
      </View>
    </View>
  )
}

/** Sayfalı listelerde "Daha fazla göster" (sunucu page/pageSize). */
export function LoadMore({ shown, total, loading, onPress }: { shown: number; total: number; loading: boolean; onPress: () => void }) {
  if (shown >= total) return null
  return <Button title={`Daha fazla göster (${total - shown})`} variant="secondary" onPress={onPress} loading={loading} />
}

/** Boş liste ve açıklama metni. */
export function EmptyText({ children }: { children: ReactNode }) {
  return <AppText style={styles.muted}>{children}</AppText>
}

/** Kart içi alt başlık ("Yaklaşan randevu"). */
export function SubTitle({ children }: { children: ReactNode }) {
  return (
    <AppText weight="semibold" style={styles.subTitle} accessibilityRole="header">
      {children}
    </AppText>
  )
}

function initials(name: string): string {
  return name
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part.charAt(0).toLocaleUpperCase('tr-TR'))
    .join('')
}

const badgeTones: Record<BadgeTone, { box: object; text: object }> = {
  // Nötr rozet gri OBS panelinin içinde de seçilsin diye kenarlıklı; diğerlerinde kenarlık zeminle aynı renk
  neutral: { box: { backgroundColor: colors.surfaceObs, borderColor: colors.borderInput }, text: { color: colors.textSubtle } },
  info: { box: { backgroundColor: colors.primarySoft, borderColor: colors.primarySoft }, text: { color: colors.primary } },
  warning: { box: { backgroundColor: colors.warningSoft, borderColor: colors.warningSoft }, text: { color: colors.warning } },
  success: { box: { backgroundColor: colors.successSoft, borderColor: colors.successSoft }, text: { color: colors.success } },
}

const styles = StyleSheet.create({
  flex: { flex: 1 },
  card: {
    backgroundColor: colors.surface,
    borderWidth: 1,
    borderColor: colors.border,
    borderRadius: radii.lg,
    padding: spacing.lg,
    gap: spacing.md,
  },
  cardHeader: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between', gap: spacing.sm },
  cardTitle: { fontSize: fontSizes.title, flexShrink: 1 },
  obsPanel: {
    backgroundColor: colors.surfaceObs,
    borderWidth: 1,
    borderColor: colors.border,
    borderRadius: radii.lg,
    padding: spacing.lg,
    gap: spacing.md,
  },
  obsChip: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 3,
    paddingHorizontal: spacing.sm,
    paddingVertical: 2,
    borderRadius: radii.sm,
    borderWidth: 1,
    borderColor: colors.borderInput,
    backgroundColor: colors.surface,
  },
  obsChipText: { fontSize: fontSizes.xs, color: colors.textSubtle },
  badge: { alignSelf: 'flex-start', paddingHorizontal: spacing.sm, paddingVertical: 2, borderRadius: radii.sm, borderWidth: 1 },
  badgeText: { fontSize: fontSizes.xs },
  tile: {
    flexGrow: 1,
    flexBasis: '45%',
    backgroundColor: colors.surface,
    borderRadius: radii.md,
    borderWidth: 1,
    borderColor: colors.border,
    padding: spacing.md,
    gap: 2,
  },
  tileLabel: { fontSize: fontSizes.sm, color: colors.textMuted },
  tileValue: { fontSize: 22, color: colors.text },
  tileSuffix: { fontSize: fontSizes.md, color: colors.textMuted, fontFamily: fonts.regular },
  advisor: {
    backgroundColor: colors.surfaceObs,
    borderWidth: 1,
    borderColor: colors.border,
    borderRadius: radii.lg,
    padding: spacing.lg,
    gap: spacing.xs,
  },
  advisorTop: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, marginBottom: spacing.xs },
  advisorName: { fontSize: fontSizes.title },
  avatar: {
    width: 48,
    height: 48,
    borderRadius: 24,
    backgroundColor: colors.navy,
    alignItems: 'center',
    justifyContent: 'center',
  },
  avatarText: { color: colors.textOnPrimary, fontSize: fontSizes.lg },
  actions: { marginTop: spacing.sm, gap: spacing.sm },
  secondary: { fontSize: fontSizes.md, color: colors.textSecondary },
  muted: { fontSize: fontSizes.sm, color: colors.textMuted },
  dateBox: {
    width: 48,
    paddingVertical: spacing.xs,
    borderRadius: radii.md,
    backgroundColor: colors.primarySoft,
    alignItems: 'center',
  },
  dateWeekday: { fontSize: fontSizes.xs, color: colors.primary },
  dateDay: { fontSize: fontSizes.title, color: colors.primary },
  link: { minHeight: 44, justifyContent: 'center' },
  linkText: { color: colors.primary, fontSize: fontSizes.md },
  field: { gap: spacing.xs },
  fieldLabel: { fontSize: fontSizes.md, color: colors.textSecondary },
  chips: { flexDirection: 'row', flexWrap: 'wrap', gap: spacing.sm },
  chip: {
    minHeight: 44,
    justifyContent: 'center',
    paddingHorizontal: spacing.md,
    borderRadius: radii.md,
    borderWidth: 1,
    borderColor: colors.borderInput,
    backgroundColor: colors.surface,
  },
  chipSelected: { borderColor: colors.primary, backgroundColor: colors.primarySoft },
  chipText: { color: colors.text, fontSize: fontSizes.md },
  chipTextSelected: { color: colors.primary, fontSize: fontSizes.md },
  inactive: { opacity: 0.55 },
  textArea: {
    minHeight: 96,
    borderWidth: 1,
    borderColor: colors.borderInput,
    borderRadius: radii.md,
    backgroundColor: colors.surface,
    padding: spacing.md,
    fontSize: fontSizes.lg,
    fontFamily: fonts.regular,
    color: colors.text,
  },
  inputError: { borderColor: colors.warning },
  fieldFooter: { flexDirection: 'row', justifyContent: 'space-between' },
  fieldError: { color: colors.warning, fontSize: fontSizes.sm, flex: 1 },
  progressTrack: { height: 6, borderRadius: 3, backgroundColor: colors.divider, overflow: 'hidden' },
  progressBar: { height: 6, backgroundColor: colors.primary },
  backdrop: { flex: 1, backgroundColor: colors.overlay, justifyContent: 'center', padding: spacing.lg },
  dialog: { backgroundColor: colors.surface, borderRadius: radii.lg, padding: spacing.lg, gap: spacing.md },
  dialogTitle: { fontSize: fontSizes.title },
  dialogActions: { flexDirection: 'row', gap: spacing.sm },
  subTitle: { fontSize: fontSizes.md, color: colors.textSecondary },
})
