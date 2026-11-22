import { useState } from 'react'
import { StyleSheet } from 'react-native'
import { errorText } from '../hooks/mutations'
import { colors, fontSizes } from '../theme'
import { Dialog, DialogActions, TextArea } from './kit'
import { Alert, AppText } from './ui'

const NOTE_MAX = 500

/**
 * Açıklamalı onay penceresi (web'deki NoteActionDialog): randevu iptali, talep reddi, belge düzeltme isteği.
 * Açıklama zorunluysa boş gönderilemez; boşluklar kırpılır, boş açıklama null gider.
 */
export function NoteActionDialog({
  title,
  description,
  confirmLabel,
  noteLabel,
  noteRequired = false,
  requiredMessage = 'Bir açıklama yazın.',
  maxLength = NOTE_MAX,
  pending,
  error,
  onConfirm,
  onClose,
}: {
  title: string
  description: string
  confirmLabel: string
  noteLabel: string
  noteRequired?: boolean
  requiredMessage?: string
  maxLength?: number
  pending: boolean
  error: unknown
  onConfirm: (note: string | null) => void
  onClose: () => void
}) {
  const [note, setNote] = useState('')
  const [fieldError, setFieldError] = useState<string>()

  const confirm = () => {
    const trimmed = note.trim()
    if (noteRequired && !trimmed) {
      setFieldError(requiredMessage)
      return
    }
    onConfirm(trimmed || null)
  }

  return (
    <Dialog title={title} onClose={onClose}>
      {error ? <Alert>{errorText(error, 'İşlem yapılamadı. Lütfen tekrar deneyin.')}</Alert> : null}
      <AppText style={styles.description}>{description}</AppText>
      <TextArea
        label={noteRequired ? noteLabel : `${noteLabel} (isteğe bağlı)`}
        maxLength={maxLength}
        value={note}
        onChangeText={(text) => {
          setNote(text)
          if (fieldError) setFieldError(undefined)
        }}
        error={fieldError}
      />
      <DialogActions confirmLabel={confirmLabel} onCancel={onClose} onConfirm={confirm} loading={pending} />
    </Dialog>
  )
}

const styles = StyleSheet.create({
  description: { fontSize: fontSizes.md, color: colors.textSecondary },
})
