/** Sunucudaki şifre kurallarıyla aynı (en az 8 karakter, rakam, küçük ve büyük harf). Asıl kontrol sunucudadır. */
export function passwordRuleError(password: string): string | undefined {
  if (password.length < 8) return 'Şifre en az 8 karakter olmalıdır.'
  if (!/\d/.test(password)) return 'Şifre en az bir rakam içermelidir.'
  if (password.toLocaleLowerCase('tr-TR') === password) return 'Şifre en az bir büyük harf içermelidir.'
  if (password.toLocaleUpperCase('tr-TR') === password) return 'Şifre en az bir küçük harf içermelidir.'
  return undefined
}
