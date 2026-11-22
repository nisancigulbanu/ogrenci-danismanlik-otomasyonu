import { appointmentBadge, formatDayLong, formatSlotLong, responseNoteLabel, weekRangeLabel } from './appointments'
import { checkFile, documentBadge, fileKindLabel, formatFileSize } from './documents'
import { formatDate, formatGpa } from './format'
import { mobileRouteFor } from './notificationLinks'
import { badgeCount, formatNotificationTime } from './notifications'
import { nextPageParam } from './paging'
import { absenceText, homeSummary, mandatoryNote } from './studentHome'

describe('tarih biçimleri (Türkçe)', () => {
  it('formats dates the way the design asks', () => {
    expect(formatDate('2026-10-14')).toBe('14 Eki 2026')
    expect(formatDayLong('2026-10-28')).toBe('Çarşamba 28 Ekim')
    expect(formatSlotLong('2026-10-28', '14:00:00', '14:20:00')).toBe('Çarşamba 28 Ekim, 14:00–14:20')
    expect(weekRangeLabel('2026-10-26')).toBe('26 – 30 Ekim 2026')
    expect(formatGpa(1.9)).toBe('1.90')
  })
})

describe('randevu ve belge rozetleri', () => {
  it('always gives a text label; warning tone for attention states', () => {
    expect(appointmentBadge({ effectiveStatus: 'Pending', timeChanged: false, date: '2026-11-25', cancelledByRole: null })).toEqual({
      label: 'Onay bekliyor',
      tone: 'neutral',
    })
    expect(appointmentBadge({ effectiveStatus: 'Proposed', timeChanged: true, date: '2026-11-26', cancelledByRole: null })).toEqual({
      label: 'Saat değişti → 26 Kas',
      tone: 'warning',
    })
    expect(documentBadge({ effectiveStatus: 'CorrectionRequested' })).toEqual({ label: 'Düzeltme istendi', tone: 'warning' })
    expect(documentBadge({ effectiveStatus: 'Reviewed' })).toEqual({ label: 'İncelendi', tone: 'success' })
  })
})

describe('randevu açıklaması etiketi', () => {
  it('labels the student’s own cancellation note as theirs, not the advisor’s', () => {
    expect(responseNoteLabel({ status: 'Cancelled', cancelledByRole: 'Student' }, 'student')).toBe('Açıklamanız')
    expect(responseNoteLabel({ status: 'Cancelled', cancelledByRole: 'Advisor' }, 'student')).toBe('Danışman notu')
    expect(responseNoteLabel({ status: 'Rejected', cancelledByRole: null }, 'student')).toBe('Danışman notu')
    expect(responseNoteLabel({ status: 'Proposed', cancelledByRole: null }, 'student')).toBe('Danışman notu')
    expect(responseNoteLabel({ status: 'Cancelled', cancelledByRole: 'Student' }, 'advisor')).toBe('Öğrencinin açıklaması')
    expect(responseNoteLabel({ status: 'Cancelled', cancelledByRole: 'Advisor' }, 'advisor')).toBe('Notunuz')
  })
})

describe('dosya ön kontrolü', () => {
  it('accepts PDF/JPG/PNG up to 10 MB and rejects the rest', () => {
    expect(checkFile({ name: 'Staj.PDF', size: 1000 })).toBeNull()
    expect(checkFile({ name: 'foto.jpeg', size: 10 * 1024 * 1024 })).toBeNull()
    expect(checkFile({ name: 'foto.jpg', size: 10 * 1024 * 1024 + 1 })).toBe('Dosya en fazla 10 MB olabilir.')
    expect(checkFile({ name: 'virus.exe', size: 1000 })).toBe('Yalnızca PDF, JPG veya PNG dosyası yüklenebilir.')
    expect(checkFile({ name: 'bos.pdf', size: 0 })).toBe('Dosya boş.')
    expect(formatFileSize(1_500_000)).toBe('1.4 MB')
    expect(fileKindLabel('a.jpeg')).toBe('JPG')
  })
})

describe('ana sayfa metinleri', () => {
  it('puts the student’s own tasks first and never mentions risk', () => {
    expect(homeSummary({ proposedCount: 0, documentCorrectionCount: 0, nextAppointment: null })).toBe('Bekleyen bir işiniz yok')
    expect(
      homeSummary({
        proposedCount: 1,
        documentCorrectionCount: 2,
        nextAppointment: { id: 1, date: '2026-11-25', startTime: '14:00:00', meetingType: 'InPerson', topic: 'Other' },
      }),
    ).toBe('Yanıt bekleyen 1 saat öneriniz var · 2 belgeniz için düzeltme istendi · Sıradaki randevunuz Çarşamba 25 Kasım, 14:00')
    expect(mandatoryNote({ hasCurriculum: true, overdueMandatoryCount: 3 })).toBe('3 dersin planlandığı yarıyıl geride kaldı')
    expect(absenceText({ absenceCount: null, absenceLimit: 4 })).toBe('—')
  })
})

describe('bildirimler', () => {
  it('maps web links to mobile routes and keeps unknown ones on the list', () => {
    expect(mobileRouteFor('/randevularim')).toBe('/ogrenci/randevular')
    expect(mobileRouteFor('/belgelerim/')).toBe('/ogrenci/belgeler')
    expect(mobileRouteFor('/randevularim?durum=bekleyen')).toBe('/ogrenci/randevular')
    expect(mobileRouteFor('/ogrencilerim')).toBeNull()
    expect(mobileRouteFor('https://kotu.example/randevularim')).toBeNull()
  })

  it('shows counts above 9 as 9+ and relative times', () => {
    expect(badgeCount(12)).toBe('9+')
    expect(badgeCount(3)).toBe('3')
    const now = new Date('2026-11-20T12:00:00')
    expect(formatNotificationTime(new Date('2026-11-20T11:45:00').toISOString(), now)).toBe('15 dk önce')
    expect(formatNotificationTime(new Date('2026-11-19T09:00:00').toISOString(), now)).toBe('dün')
  })
})

describe('sayfalama', () => {
  it('asks for the next page only while items remain', () => {
    expect(nextPageParam({ page: 1, pageSize: 10, totalCount: 25 })).toBe(2)
    expect(nextPageParam({ page: 3, pageSize: 10, totalCount: 25 })).toBeUndefined()
    expect(nextPageParam({ page: 1, pageSize: 10, totalCount: 10 })).toBeUndefined()
  })
})
