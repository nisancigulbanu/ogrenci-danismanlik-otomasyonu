/**
 * API adresi. Android emülatöründe bilgisayarın localhost'u 10.0.2.2'dir. Fiziksel cihaz veya başka bir sunucu için
 * EXPO_PUBLIC_API_URL ortam değişkeniyle değiştirilir (ör. http://192.168.1.20:5249).
 */
export const API_URL = (process.env.EXPO_PUBLIC_API_URL ?? 'http://10.0.2.2:5249').replace(/\/$/, '')

/** Bir isteğin en fazla bekleme süresi; aşılırsa "sunucuya bağlanılamadı" sayılır. */
export const REQUEST_TIMEOUT_MS = 15_000

/** Dosya yükleme ve indirmenin en fazla süresi (10 MB'lık dosya yavaş bağlantıda 15 sn'ye sığmayabilir). */
export const TRANSFER_TIMEOUT_MS = 120_000
