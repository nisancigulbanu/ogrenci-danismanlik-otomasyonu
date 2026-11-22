import { ChevronLeft, ChevronRight } from 'lucide-react-native'
import { useState } from 'react'
import { Pressable, StyleSheet, View } from 'react-native'
import type { AppointmentSlot, AppointmentSlots } from '../api/types'
import { addDays, formatDayLong, formatTime, weekRangeLabel } from '../lib/appointments'
import { calendarBoxParts } from '../lib/format'
import { colors, fontSizes, radii, spacing } from '../theme'
import { EmptyText } from './kit'
import { AppText } from './ui'

export interface SelectedSlot {
  date: string
  startTime: string
  endTime: string
}

interface WeekSlotPickerProps {
  data: Pick<AppointmentSlots, 'weekStart' | 'firstWeekStart' | 'lastWeekStart' | 'slots'>
  selected: SelectedSlot | null
  onSelect: (slot: SelectedSlot) => void
  onWeekChange: (weekStart: string) => void
  /** Hafta yüklenirken düğmeler pasif kalır. */
  busy?: boolean
}

const stateText: Record<AppointmentSlot['state'], string> = { Available: 'müsait', Taken: 'dolu', Past: 'geçti' }

/** Haftanın müsait dilimi olan ilk günü; yoksa pazartesi. */
function firstDayWithSlots(data: WeekSlotPickerProps['data']): string {
  return data.slots.find((s) => s.state === 'Available')?.date ?? data.weekStart
}

/**
 * Haftalık randevu dilimi seçici, mobil düzen (web'deki WeekSlotPicker, tasarım 13). Önce gün, sonra o günün saati
 * seçilir. Dolu ve geçmiş dilimler pasiftir; durum yalnızca renkle değil, üstü çizili yazı ve ekran okuyucu metniyle
 * de belirtilir. Dilimlerin durumunu sunucu hesaplar.
 */
export function WeekSlotPicker({ data, selected, onSelect, onWeekChange, busy }: WeekSlotPickerProps) {
  const days = [0, 1, 2, 3, 4].map((offset) => addDays(data.weekStart, offset))
  const [chosenDay, setChosenDay] = useState(() => firstDayWithSlots(data))
  // Hafta değişince seçili gün yeni haftanın ilk uygun günü olur
  const day = days.includes(chosenDay) ? chosenDay : firstDayWithSlots(data)
  const canGoBack = data.weekStart > data.firstWeekStart
  const canGoForward = data.weekStart < data.lastWeekStart
  const daySlots = data.slots.filter((s) => s.date === day)

  const changeWeek = (offset: number) => {
    const next = addDays(data.weekStart, offset)
    setChosenDay(next)
    onWeekChange(next)
  }

  return (
    <View style={styles.picker}>
      <View style={styles.weekNav}>
        <NavButton label="Önceki hafta" disabled={!canGoBack || busy} onPress={() => changeWeek(-7)} direction="left" />
        <AppText weight="semibold" style={styles.weekLabel} accessibilityLiveRegion="polite">
          {weekRangeLabel(data.weekStart)}
        </AppText>
        <NavButton label="Sonraki hafta" disabled={!canGoForward || busy} onPress={() => changeWeek(7)} direction="right" />
      </View>

      <View style={styles.days} accessibilityRole="tablist">
        {days.map((d) => {
          const { weekday, day: dayNumber } = calendarBoxParts(d)
          const available = data.slots.filter((s) => s.date === d && s.state === 'Available').length
          const active = d === day
          return (
            <Pressable
              key={d}
              accessibilityRole="tab"
              accessibilityState={{ selected: active }}
              accessibilityLabel={`${formatDayLong(d)}, ${available} müsait saat`}
              onPress={() => setChosenDay(d)}
              style={[styles.day, active && styles.dayActive]}
            >
              <AppText weight="medium" style={[styles.dayWeekday, active && styles.dayTextActive]}>
                {weekday}
              </AppText>
              <AppText weight="semibold" style={[styles.dayNumber, active && styles.dayTextActive]}>
                {dayNumber}
              </AppText>
              <AppText style={[styles.dayCount, active && styles.dayTextActive]}>{available > 0 ? available : '—'}</AppText>
            </Pressable>
          )
        })}
      </View>

      <AppText weight="medium" style={styles.dayTitle}>
        {formatDayLong(day)}
      </AppText>
      {daySlots.length === 0 ? <EmptyText>Bu gün için müsait saat yok.</EmptyText> : null}
      <View style={styles.slots}>
        {daySlots.map((slot) => {
          const isSelected = selected !== null && selected.date === slot.date && selected.startTime === slot.startTime
          const unavailable = slot.state !== 'Available'
          return (
            <Pressable
              key={slot.startTime}
              accessibilityRole="button"
              accessibilityLabel={`${formatTime(slot.startTime)}, ${isSelected ? 'seçili' : stateText[slot.state]}`}
              accessibilityState={{ disabled: unavailable || busy, selected: isSelected }}
              disabled={unavailable || busy}
              onPress={() => onSelect({ date: slot.date, startTime: slot.startTime, endTime: slot.endTime })}
              style={[styles.slot, isSelected && styles.slotSelected, unavailable && styles.slotUnavailable]}
            >
              <AppText
                weight={isSelected ? 'semibold' : 'medium'}
                style={[styles.slotText, isSelected && styles.slotTextSelected, unavailable && styles.slotTextUnavailable]}
              >
                {formatTime(slot.startTime)}
              </AppText>
            </Pressable>
          )
        })}
      </View>
    </View>
  )
}

function NavButton({ label, disabled, onPress, direction }: { label: string; disabled?: boolean; onPress: () => void; direction: 'left' | 'right' }) {
  const Icon = direction === 'left' ? ChevronLeft : ChevronRight
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityLabel={label}
      accessibilityState={{ disabled: !!disabled }}
      disabled={disabled}
      onPress={onPress}
      hitSlop={6}
      style={[styles.navButton, disabled && styles.navDisabled]}
    >
      <Icon size={20} color={colors.text} />
    </Pressable>
  )
}

const styles = StyleSheet.create({
  picker: { gap: spacing.md },
  weekNav: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between' },
  weekLabel: { fontSize: fontSizes.lg, flex: 1, textAlign: 'center' },
  navButton: {
    width: 44,
    height: 44,
    borderRadius: radii.md,
    borderWidth: 1,
    borderColor: colors.borderInput,
    alignItems: 'center',
    justifyContent: 'center',
    backgroundColor: colors.surface,
  },
  navDisabled: { opacity: 0.4 },
  days: { flexDirection: 'row', gap: spacing.xs },
  day: {
    flex: 1,
    alignItems: 'center',
    paddingVertical: spacing.sm,
    borderRadius: radii.md,
    borderWidth: 1,
    borderColor: colors.border,
    backgroundColor: colors.surface,
  },
  dayActive: { backgroundColor: colors.primary, borderColor: colors.primary },
  dayWeekday: { fontSize: fontSizes.xs, color: colors.textMuted },
  dayNumber: { fontSize: fontSizes.title, color: colors.text },
  dayCount: { fontSize: fontSizes.xs, color: colors.textMuted },
  dayTextActive: { color: colors.textOnPrimary },
  dayTitle: { fontSize: fontSizes.md, color: colors.textSecondary },
  slots: { flexDirection: 'row', flexWrap: 'wrap', gap: spacing.sm },
  slot: {
    minWidth: 76,
    minHeight: 44,
    alignItems: 'center',
    justifyContent: 'center',
    borderRadius: radii.md,
    borderWidth: 1,
    borderColor: colors.primary,
    backgroundColor: colors.surface,
  },
  slotSelected: { backgroundColor: colors.primary },
  slotUnavailable: { borderColor: colors.border, backgroundColor: colors.surfaceObs },
  slotText: { color: colors.primary, fontSize: fontSizes.lg },
  slotTextSelected: { color: colors.textOnPrimary },
  slotTextUnavailable: { color: colors.textMuted, textDecorationLine: 'line-through' },
})
