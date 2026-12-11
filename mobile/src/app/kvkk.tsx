import { useMutation, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { StyleSheet, View } from 'react-native'
import { authApi } from '../api/auth'
import { ApiError, NetworkError } from '../api/client'
import { useAuth } from '../auth/AuthContext'
import { Guard } from '../auth/Guard'
import { paths } from '../auth/paths'
import type { KvkkDocument } from '../api/types'
import { AccountSetup } from '../components/AccountSetup'
import { Checkbox } from '../components/kit'
import { Alert, AppText, Button, Loading } from '../components/ui'
import { markdownBlocks } from '../lib/markdown'
import { colors, fontSizes, radii, spacing } from '../theme'

/**
 * KVKK onayı (ilk girişte ya da metin sürümü değiştiğinde, 9.3): öğrenci açık rıza maddelerini, personel gizlilik
 * taahhüdünü tek tek işaretler; tümü işaretlenmeden devam edilemez. Onaydan sonra sunucu yeni token döner;
 * yeni refresh token güvenli depoya yazılır, yönlendirmeyi Guard yapar.
 */
export default function KvkkScreen() {
  return (
    <Guard path={paths.kvkk}>
      <KvkkConsent />
    </Guard>
  )
}

function KvkkConsent() {
  const { user } = useAuth()
  const isStudent = user?.roles.includes('Student') ?? false
  const documents = useQuery({ queryKey: ['kvkk-documents'], queryFn: authApi.getKvkkDocuments })
  const consent = useMutation({ mutationFn: authApi.acceptKvkk })
  const [checked, setChecked] = useState<string[]>([])

  const docs = documents.data
  const items = docs ? (isStudent ? docs.studentItems : docs.staffItems) : []
  const allChecked = items.length > 0 && items.every((i) => checked.includes(i.key))
  const toggle = (key: string, on: boolean) => setChecked((prev) => (on ? [...prev, key] : prev.filter((k) => k !== key)))

  return (
    <AccountSetup title="Kişisel verilerin korunması">
      <AppText style={{ color: colors.textSecondary }}>
        {isStudent
          ? 'Danışmanınız bilgilerinizi görebilmeden önce aşağıdaki metinleri okuyup her maddeyi ayrı ayrı onaylamanız gerekiyor.'
          : 'Öğrenci verilerine erişmeden önce aydınlatma metnini okuyup gizlilik taahhüdünü onaylamanız gerekiyor.'}
      </AppText>

      {documents.isPending ? <Loading label="Metinler yükleniyor" /> : null}
      {documents.isError ? <Alert>Metinler yüklenemedi. Bağlantınızı kontrol edip tekrar deneyin.</Alert> : null}
      {docs ? (
        <>
          <DocumentView document={docs.notice} label="Aydınlatma metni" />
          <DocumentView document={docs.cookies} label="Çerez bilgilendirmesi" />
          <DocumentView
            document={isStudent ? docs.explicitConsent : docs.staffConfidentiality}
            label={isStudent ? 'Açık rıza metni' : 'Gizlilik taahhütnamesi'}
          />
          <AppText style={styles.version}>Metin sürümü {docs.version}</AppText>
          <View style={styles.items} accessibilityLabel="Onay maddeleri">
            {items.map((item) => (
              <Checkbox
                key={item.key}
                label={item.label}
                checked={checked.includes(item.key)}
                onChange={(on) => toggle(item.key, on)}
              />
            ))}
          </View>
        </>
      ) : null}

      {consent.isError ? (
        <Alert>
          {consent.error instanceof ApiError || consent.error instanceof NetworkError
            ? consent.error.message
            : 'Onay kaydedilemedi. Lütfen tekrar deneyin.'}
        </Alert>
      ) : null}

      <Button title="Onaylıyorum, devam et" onPress={() => consent.mutate(checked)} loading={consent.isPending} disabled={!allChecked} />
      <AppText style={styles.version}>
        Sistemi kullanabilmek için tüm maddeleri onaylamanız gerekir. Onay vermek istemiyorsanız çıkış yapabilirsiniz.
        {isStudent ? ' Rızanızı web sitesindeki "KVKK ve gizlilik" sayfasından geri alabilirsiniz.' : ''}
      </AppText>
    </AccountSetup>
  )
}

function DocumentView({ document, label }: { document: KvkkDocument; label: string }) {
  return (
    <View style={styles.notice} accessibilityLabel={label}>
      {markdownBlocks(document.content).map((block, i) => (
        <AppText
          key={i}
          weight={block.kind === 'heading' ? 'semibold' : 'regular'}
          accessibilityRole={block.kind === 'heading' ? 'header' : undefined}
          style={block.kind === 'heading' ? styles.heading : block.kind === 'quote' ? styles.quote : styles.paragraph}
        >
          {block.kind === 'bullet' ? `•  ${block.text}` : block.text}
        </AppText>
      ))}
    </View>
  )
}

const styles = StyleSheet.create({
  notice: {
    gap: spacing.sm,
    padding: spacing.md,
    borderRadius: radii.md,
    backgroundColor: colors.surfaceObs,
  },
  heading: { fontSize: fontSizes.lg, marginTop: spacing.xs },
  paragraph: { fontSize: fontSizes.md, color: colors.textSecondary, lineHeight: 21 },
  // Web'deki blockquote ile aynı: turuncu zemin = dikkat
  quote: {
    fontSize: fontSizes.md,
    lineHeight: 21,
    color: colors.warning,
    backgroundColor: colors.warningSoft,
    borderRadius: radii.md,
    paddingVertical: 10,
    paddingHorizontal: 14,
    overflow: 'hidden',
  },
  version: { fontSize: fontSizes.xs, color: colors.textMuted },
  items: { gap: spacing.md },
})
