import type { InfoFormFields, InfoFormResponse } from '../api/types'

/** Doldurulmuş, geçerli bir bilgi formu (Konya doğumlu, ailesi Ankara'da, babası vefat etmiş). */
export const filledFields: InfoFormFields = {
  nationalId: '10000000146',
  bloodType: 'AbPositive',
  mobilePhone: '0532 123 45 67',
  personalEmail: 'mehmet@example.com',
  birthProvinceCode: 42,
  birthDate: '2003-05-10',
  nationality: 'T.C.',
  housing: 'KykDormitory',
  housingOtherDescription: null,
  familyProvinceCode: 6,
  familyAddress: null,
  familyPhone: '0312 000 00 00',
  highSchool: 'Konya Anadolu Lisesi',
  hasReportedDisability: true,
  disabilityPercentage: 40,
  disabilityDescription: 'İşitme',
  hasChronicCondition: false,
  chronicConditionDescription: null,
  isMartyrOrVeteranRelative: true,
  grewUpInStateCare: false,
  mother: {
    fullName: 'Ayşe Yılmaz',
    phone: '0532 000 00 00',
    occupation: null,
    hasSocialSecurity: false,
    workplace: null,
    monthlyIncome: null,
    education: 'Primary',
    isAlive: true,
    deathYear: null,
  },
  father: {
    fullName: 'Ali Yılmaz',
    phone: null,
    occupation: null,
    hasSocialSecurity: null,
    workplace: null,
    monthlyIncome: null,
    education: 'HighSchool',
    isAlive: false,
    deathYear: 2020,
  },
  parentsRelationship: null,
  hasDisabledFamilyMember: false,
  disabledFamilyMemberIsMother: false,
  disabledFamilyMemberIsFather: false,
  disabledFamilyMemberIsSibling: false,
  disabledSiblingDescription: null,
  householdMonthlyIncome: 25000.5,
  familyHome: 'Rented',
  ownsSummerHouse: false,
  ownsShop: false,
  ownsRentalHouse: false,
  ownsCar: true,
  siblingsInPrimarySchool: 0,
  siblingsInHighSchool: 1,
  siblingsInUniversityInCity: 0,
  siblingsInUniversityOutOfCity: 1,
  siblingCount: 2,
  receivesScholarship: true,
  employment: 'PartTime',
  studentMonthlyIncome: 8000,
  householdSize: 4,
  realEstateCount: 0,
  vehicleCount: 1,
  hasUnreportedHealthIssue: false,
  unreportedHealthIssueDescription: null,
  isNationalAthlete: false,
  isDisasterVictim: false,
}

/** Henüz açılmamış form yanıtı (8.2: durum "NotStarted", %0). */
export function emptyForm(studentId: number, canEdit: boolean): InfoFormResponse {
  return {
    studentId,
    fields: null,
    birthProvinceName: null,
    familyProvinceName: null,
    submittedAt: null,
    updatedAt: null,
    canEdit,
    scholarships: [],
    photoUploadedAt: null,
    status: 'NotStarted',
    completion: {
      percent: 0,
      filled: 0,
      required: 29,
      missing: [
        { key: 'mobilePhone', label: 'Cep telefonu', step: 1 },
        { key: 'housing', label: 'Kaldığınız yer', step: 2 },
      ],
    },
  }
}

export function filledForm(studentId: number, canEdit: boolean): InfoFormResponse {
  return {
    studentId,
    fields: filledFields,
    birthProvinceName: 'Konya',
    familyProvinceName: 'Ankara',
    submittedAt: '2026-11-20T09:00:00Z',
    updatedAt: null,
    canEdit,
    photoUploadedAt: null,
    status: 'Submitted',
    completion: { percent: 100, filled: 30, required: 30, missing: [] },
    scholarships: [
      { id: 1, type: 'KykLoan', name: 'KYK Öğrenim Kredisi', monthlyAmount: 3000, isRepayable: true },
      { id: 2, type: 'Other', name: 'Türkiye Diyanet Vakfı', monthlyAmount: 1500, isRepayable: false },
    ],
  }
}

/** Taslak form (8.2): iki zorunlu alan eksik, gönderilmedi. */
export function draftForm(studentId: number, canEdit: boolean): InfoFormResponse {
  return {
    ...filledForm(studentId, canEdit),
    fields: { ...filledFields, vehicleCount: null, hasReportedDisability: null },
    submittedAt: null,
    updatedAt: '2026-11-21T10:00:00Z',
    status: 'Draft',
    completion: {
      percent: 93,
      filled: 28,
      required: 30,
      missing: [
        { key: 'hasReportedDisability', label: 'Engel durumu', step: 2 },
        { key: 'vehicleCount', label: 'Araç sayısı', step: 5 },
      ],
    },
  }
}

export const provinces = [
  { code: 6, name: 'Ankara' },
  { code: 34, name: 'İstanbul' },
  { code: 42, name: 'Konya' },
]
