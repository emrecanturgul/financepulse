# Git Çalışma Düzeni

## Branch yapısı
- `main`: Her zaman derlenen, çalışan kod. Doğrudan main'e commit atılmaz.
- `feature/...`: Her görev için ayrı branch açılır. Örnek: `feature/evds-client`
- İş bitince Pull Request açılır ve **Squash and merge** ile main'e alınır.

## Sürüm etiketleri
Her faz demosu öncesinde main'e tag atılır: `v0.1-faz1`, `v0.2-faz2` ...

## Commit mesajları
- `feat:` yeni özellik
- `fix:` hata düzeltme
- `docs:` doküman ve rapor
- `chore:` kurulum ve ayar
- `test:` testler