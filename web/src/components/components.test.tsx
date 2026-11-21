import { render } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { passwordRuleError } from '../auth/passwordRules'
import { withAblative } from '../lib/format'
import { initialsOf } from './initials'
import { SimpleMarkdown } from './SimpleMarkdown'

describe('withAblative (sayfalama özeti)', () => {
  it('follows vowel harmony and consonant hardening', () => {
    expect(withAblative('öğrenci')).toBe('öğrenciden')
    expect(withAblative('belge')).toBe('belgeden')
    expect(withAblative('bildirim')).toBe('bildirimden')
    expect(withAblative('randevu')).toBe('randevudan')
    expect(withAblative('talep')).toBe('talepten')
    expect(withAblative('not')).toBe('nottan')
  })
})

describe('initialsOf', () => {
  it.each([
    ['Dr. Öğr. Üyesi Ayşe Kaya', 'AK'],
    ['Mehmet Yılmaz', 'MY'],
    ['ışık irem', 'Iİ'],          // Türkçe büyük harf kuralı
    ['Prof. Dr. Elif Şahin', 'EŞ'],
  ])('%s -> %s', (name, expected) => {
    expect(initialsOf(name)).toBe(expected)
  })
})

describe('passwordRuleError', () => {
  it.each([
    ['kisa1A', 'Şifre en az 8 karakter olmalıdır.'],
    ['SifreYok', 'Şifre en az bir rakam içermelidir.'],
    ['sifre123', 'Şifre en az bir büyük harf içermelidir.'],
    ['SIFRE123', 'Şifre en az bir küçük harf içermelidir.'],
    ['YeniSifre123', undefined],
  ])('%s', (password, expected) => {
    expect(passwordRuleError(password)).toBe(expected)
  })
})

describe('SimpleMarkdown', () => {
  it('renders headings, lists and bold text', () => {
    const { container } = render(<SimpleMarkdown source={'# Başlık\n\n- **Kimlik:** ad, soyad\n- İkinci'} />)

    expect(container.querySelector('h2')).toHaveTextContent('Başlık')
    expect(container.querySelectorAll('li')).toHaveLength(2)
    expect(container.querySelector('strong')).toHaveTextContent('Kimlik:')
  })

  it('does not interpret html', () => {
    const { container } = render(<SimpleMarkdown source={'<img src=x onerror=alert(1)>'} />)

    expect(container.querySelector('img')).toBeNull()
    expect(container).toHaveTextContent('<img src=x onerror=alert(1)>')
  })
})
