import { describeAlert } from './alerts'
import { attentionReasons, dashboardSummary, oldestPendingNote, studentBadge } from './dashboard'
import { addMonthsIso, formatTrDate, futureQuickDates, parseTrDate, pastQuickDates } from './dateInput'
import { initialNoteState, noteInitialValuesFrom, toNoteRequest, validateMeetingNote } from './meetingNotes'
import { mobileRouteFor } from './notificationLinks'
import { advisorDashboard, studentAlerts } from '../test/fixtures'

describe('tarih girişi (GG.AA.YYYY)', () => {
  it('parses valid Turkish dates and rejects days that do not exist', () => {
    expect(parseTrDate('14.10.2026')).toBe('2026-10-14')
    expect(parseTrDate('1/2/2026')).toBe('2026-02-01')
    expect(parseTrDate(' 29.02.2028 ')).toBe('2028-02-29')
    expect(parseTrDate('29.02.2026')).toBeNull()
    expect(parseTrDate('31.04.2026')).toBeNull()
    expect(parseTrDate('00.10.2026')).toBeNull()
    expect(parseTrDate('14.13.2026')).toBeNull()
    expect(parseTrDate('2026-10-14')).toBeNull()
    expect(parseTrDate('')).toBeNull()
    expect(formatTrDate('2026-10-04')).toBe('04.10.2026')
  })

  it('offers quick dates; one month later clamps to the month end', () => {
    expect(pastQuickDates('2026-03-01')).toEqual([
      { label: 'Bugün', value: '2026-03-01' },
      { label: 'Dün', value: '2026-02-28' },
    ])
    expect(futureQuickDates('2026-01-31').map((q) => q.value)).toEqual(['2026-02-07', '2026-02-14', '2026-02-28'])
    expect(addMonthsIso('2026-12-15', 1)).toBe('2027-01-15')
  })
})

describe('görüşme notu kuralları', () => {
  const today = '2026-11-20'
  const base = initialNoteState(today)

  it('requires a date and a summary, rejects future dates and a follow-up date before the meeting', () => {
    expect(validateMeetingNote({ ...base, meetingDate: '', summary: '  ' }, today)).toEqual({
      meetingDate: 'Görüşme tarihini girin.',
      summary: 'Görüşme özetini yazın.',
    })
    expect(validateMeetingNote({ ...base, meetingDate: '2026-11-21', summary: 'x' }, today).meetingDate).toBe(
      'Görüşme tarihi ileri bir tarih olamaz.',
    )
    // Düzenlemede eski (ileri) tarih korunabilir
    expect(validateMeetingNote({ ...base, meetingDate: '2026-11-21', summary: 'x' }, today, '2026-11-21')).toEqual({})
    expect(
      validateMeetingNote({ ...base, summary: 'x', requiresFollowUp: true, meetingDate: '2026-11-20', nextMeetingDate: '2026-11-20' }, today)
        .nextMeetingDate,
    ).toBe('Sonraki görüşme tarihi, görüşme tarihinden sonra olmalıdır.')
  })

  it('requires a reason when the follow-up is marked (8.1)', () => {
    expect(validateMeetingNote({ ...base, summary: 'x', requiresFollowUp: true, followUpReason: '  ' }, today)).toEqual({
      followUpReason: 'Takip nedenini yazın.',
    })
    expect(validateMeetingNote({ ...base, summary: 'x', requiresFollowUp: true, followUpReason: 'GANO düştü' }, today)).toEqual({})
    // Takip yoksa neden aranmaz ve gönderilmez
    expect(validateMeetingNote({ ...base, summary: 'x', followUpReason: '' }, today)).toEqual({})
    expect(toNoteRequest({ ...base, summary: 'x', followUpReason: 'Eski neden' }).followUpReason).toBeNull()
    expect(toNoteRequest({ ...base, summary: 'x', requiresFollowUp: true, followUpReason: '  GANO düştü ' }).followUpReason).toBe('GANO düştü')
  })

  it('builds the request: trims, drops empty optionals, keeps the follow-up date only with follow-up', () => {
    expect(
      toNoteRequest({
        ...base,
        summary: '  Özet  ',
        decision: '  ',
        isSharedWithStudent: true,
        requiresFollowUp: false,
        nextMeetingDate: '2026-12-01',
        discussedAlertIds: [21],
      }),
    ).toEqual({
      meetingDate: today,
      meetingType: 'InPerson',
      topic: 'AcademicStatus',
      summary: 'Özet',
      decision: null,
      nextStep: null,
      isSharedWithStudent: true,
      requiresFollowUp: false,
      followUpReason: null,
      nextMeetingDate: null,
      discussedAlertIds: [21],
    })
  })

  it('takes prefilled values from a completed appointment only when valid', () => {
    expect(noteInitialValuesFrom({ tarih: '2026-11-18', tur: 'Online', konu: 'Career' })).toEqual({
      meetingDate: '2026-11-18',
      meetingType: 'Online',
      topic: 'Career',
    })
    expect(noteInitialValuesFrom({ tarih: '18.11.2026', tur: 'Fax', konu: 'x' })).toEqual({
      meetingDate: undefined,
      meetingType: undefined,
      topic: undefined,
    })
    expect(noteInitialValuesFrom({})).toBeUndefined()
  })
})

describe('panel metinleri (web kopyası)', () => {
  it('summarises the dashboard and the attention badge', () => {
    const data = advisorDashboard()
    expect(dashboardSummary(data)).toBe(
      'Önümüzdeki 7 günde 1 randevunuz ve 1 bekleyen talebiniz var · 2 öğrenci dikkat gerektiriyor · 1 takip görüşmesi gecikti',
    )
    expect(attentionReasons(data)).toBe('GANO')
    expect(studentBadge(data.attentionStudents[0])).toEqual({
      label: 'GANO 1.95',
      tone: 'warning',
      extraCount: 1,
      fullText: 'GANO 1.95, Takip işareti',
    })
    expect(oldestPendingNote(null, '2026-11-20')).toBe('Bekleyen talep yok')
  })

  it('describes alerts with their current values', () => {
    const [gpa] = studentAlerts().items
    expect(describeAlert(gpa, 2)).toEqual({ title: 'GANO 2.00 altına düştü', detail: 'GANO 1.95' })
  })
})

describe('danışman bildirim bağlantıları', () => {
  it('maps advisor links and keeps only the meaningful list filter', () => {
    expect(mobileRouteFor('/randevular', 'advisor')).toBe('/danisman/randevular')
    expect(mobileRouteFor('/belgeler', 'advisor')).toBe('/danisman/belgeler')
    expect(mobileRouteFor('/ogrencilerim?durum=dikkat', 'advisor')).toBe('/danisman/ogrenciler?durum=dikkat')
    expect(mobileRouteFor('/ogrencilerim?durum=<script>', 'advisor')).toBe('/danisman/ogrenciler')
    // Öğrenci bağlantısı danışmana, danışman bağlantısı öğrenciye eşlenmez
    expect(mobileRouteFor('/randevularim', 'advisor')).toBeNull()
    expect(mobileRouteFor('/randevular', 'student')).toBeNull()
    expect(mobileRouteFor('/randevular', 'webOnly')).toBeNull()
  })
})
