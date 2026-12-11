import type { MeetingNote, MeetingNoteRequest, MeetingTopic, MeetingType } from '../api/types'

/*
 * Görüşme notu formunun kuralları: web'deki web/src/pages/students/MeetingNoteDialog.tsx içindeki
 * validateMeetingNote ve toRequest'in kopyası. Asıl kontrol sunucudadır (MeetingNoteRules).
 */

// Sunucudaki MeetingNoteRules ile aynı sınırlar
export const SUMMARY_MAX = 4000
export const DECISION_MAX = 2000
export const NEXT_STEP_MAX = 1000
export const FOLLOW_UP_REASON_MAX = 300
export const TOPIC_TITLE_MAX = 100

export interface NoteFormState {
  meetingDate: string
  meetingType: MeetingType
  topic: MeetingTopic
  topicTitle: string
  summary: string
  decision: string
  nextStep: string
  isSharedWithStudent: boolean
  requiresFollowUp: boolean
  /** Takip nedeni (8.1): takip işaretlenince zorunlu */
  followUpReason: string
  nextMeetingDate: string
  /** Bu görüşmede ele alınan uyarılar ("görüşüldü" olarak bu nota bağlanır) */
  discussedAlertIds: number[]
}

export type NoteFieldErrors = Partial<Record<'meetingDate' | 'topicTitle' | 'summary' | 'followUpReason' | 'nextMeetingDate', string>>

/** Yeni not için ön doldurulan alanlar (ör. tamamlanan randevudan: tarih, tür, konu). */
export type NoteInitialValues = Partial<Pick<NoteFormState, 'meetingDate' | 'meetingType' | 'topic' | 'topicTitle'>>

export function initialNoteState(today: string, note?: MeetingNote, initialValues?: NoteInitialValues): NoteFormState {
  return {
    meetingDate: note?.meetingDate ?? initialValues?.meetingDate ?? today,
    meetingType: note?.meetingType ?? initialValues?.meetingType ?? 'InPerson',
    topic: note?.topic ?? initialValues?.topic ?? 'AcademicStatus',
    topicTitle: note?.topicTitle ?? initialValues?.topicTitle ?? '',
    summary: note?.summary ?? '',
    decision: note?.decision ?? '',
    nextStep: note?.nextStep ?? '',
    isSharedWithStudent: note?.isSharedWithStudent ?? false,
    requiresFollowUp: note?.requiresFollowUp ?? false,
    followUpReason: note?.followUpReason ?? '',
    nextMeetingDate: note?.nextMeetingDate ?? '',
    discussedAlertIds: note?.discussedAlertIds ?? [],
  }
}

/**
 * İstemci tarafı ön kontrol: kullanıcıya hızlı geri bildirim için. meetingDate boş string ise tarih girilmemiş ya da
 * geçersiz yazılmıştır (DateField geçersiz yazımı boş değer olarak bildirir).
 */
export function validateMeetingNote(form: NoteFormState, today: string, originalDate?: string): NoteFieldErrors {
  const errors: NoteFieldErrors = {}
  if (!form.meetingDate) {
    errors.meetingDate = 'Görüşme tarihini girin.'
  } else if (form.meetingDate !== originalDate && form.meetingDate > today) {
    errors.meetingDate = 'Görüşme tarihi ileri bir tarih olamaz.'
  }
  if (form.topic === 'Other' && !form.topicTitle.trim()) {
    errors.topicTitle = '"Diğer" konusu için kısa bir konu başlığı yazın.'
  }
  if (!form.summary.trim()) {
    errors.summary = 'Görüşme özetini yazın.'
  }
  if (form.requiresFollowUp && !form.followUpReason.trim()) {
    errors.followUpReason = 'Takip nedenini yazın.'
  }
  if (form.requiresFollowUp && form.nextMeetingDate && form.meetingDate && form.nextMeetingDate <= form.meetingDate) {
    errors.nextMeetingDate = 'Sonraki görüşme tarihi, görüşme tarihinden sonra olmalıdır.'
  }
  return errors
}

export function toNoteRequest(form: NoteFormState): MeetingNoteRequest {
  return {
    meetingDate: form.meetingDate,
    meetingType: form.meetingType,
    topic: form.topic,
    ...(form.topic === 'Other' ? { topicTitle: form.topicTitle.trim() } : {}),
    summary: form.summary.trim(),
    decision: form.decision.trim() || null,
    nextStep: form.nextStep.trim() || null,
    isSharedWithStudent: form.isSharedWithStudent,
    requiresFollowUp: form.requiresFollowUp,
    followUpReason: form.requiresFollowUp ? form.followUpReason.trim() : null,
    nextMeetingDate: form.requiresFollowUp && form.nextMeetingDate ? form.nextMeetingDate : null,
    discussedAlertIds: form.discussedAlertIds,
  }
}

const meetingTypes: MeetingType[] = ['InPerson', 'Online', 'Phone']
const meetingTopics: MeetingTopic[] = ['AcademicStatus', 'CourseSelection', 'Internship', 'Career', 'Personal', 'Other']

/**
 * Tamamlanan randevudan not formuna giden parametreler (web'deki newNotePath'in karşılığı) ve tersi: adresteki
 * değerler yalnızca geçerliyse kullanılır.
 */
export function noteFormParams(item: { date: string; meetingType: MeetingType; topic: MeetingTopic; topicTitle?: string | null }): Record<string, string> {
  const result: Record<string, string> = { tarih: item.date.slice(0, 10), tur: item.meetingType, konu: item.topic }
  if (item.topic === 'Other' && item.topicTitle) result.baslik = item.topicTitle
  return result
}

export function noteInitialValuesFrom(params: { tarih?: string; tur?: string; konu?: string; baslik?: string }): NoteInitialValues | undefined {
  if (!params.tarih && !params.tur && !params.konu && !params.baslik) return undefined
  const topic = meetingTopics.includes(params.konu as MeetingTopic) ? (params.konu as MeetingTopic) : undefined
  return {
    meetingDate: params.tarih && /^\d{4}-\d{2}-\d{2}$/.test(params.tarih) ? params.tarih : undefined,
    meetingType: meetingTypes.includes(params.tur as MeetingType) ? (params.tur as MeetingType) : undefined,
    topic,
    topicTitle: topic === 'Other' ? params.baslik?.trim() || undefined : undefined,
  }
}
