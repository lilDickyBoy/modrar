using System.Collections.Generic;
using System.Globalization;

namespace ModRar.Core
{
    /// <summary>English everywhere; Turkish when Windows is in Turkish (or chosen in Settings).</summary>
    public static class Loc
    {
        static Dictionary<string, string> _cur;
        public static bool IsTurkish { get; private set; }

        public static void Init(string setting)
        {
            bool tr = setting == "tr" || (setting != "en" && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr");
            IsTurkish = tr;
            _cur = tr ? Tr : En;
        }

        public static string T(string key)
        {
            if (key == null) return "";
            if ((_cur ?? En).TryGetValue(key, out var v)) return v;
            if (En.TryGetValue(key, out v)) return v;
            return key;
        }

        public static string F(string key, params object[] args)
        {
            try { return string.Format(T(key), args); } catch { return T(key); }
        }

        static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            ["app.desc"] = "Fast, modern archive manager: opens RAR, ZIP, 7Z, TAR, GZ, ISO and more; creates 7Z, ZIP and TAR archives.",
            ["btn.ok"] = "OK", ["btn.cancel"] = "Cancel", ["btn.yes"] = "Yes", ["btn.no"] = "No", ["btn.close"] = "Close", ["btn.browse"] = "Browse",
            ["type.folder"] = "Folder", ["type.file"] = "File",

            ["err.engine"] = "The compression engine is missing",
            ["err.engineSub"] = "ModRar's Engine folder (7z.exe / 7z.dll) wasn't found. Reinstall ModRar to fix this.",
            ["err.unknown"] = "Unknown error.",
            ["err.unexpected"] = "Something went wrong",
            ["err.open"] = "Couldn't open the archive",
            ["err.notArchive"] = "This file isn't an archive, or it is damaged.",

            ["tb.open"] = "Open", ["tb.openTip"] = "Open an archive",
            ["tb.compress"] = "Compress", ["tb.compressTip"] = "Create a new archive from files or a folder",
            ["tb.add"] = "Add", ["tb.addTip"] = "Add files to this archive",
            ["tb.extract"] = "Extract to", ["tb.extractTip"] = "Extract to a folder you choose",
            ["tb.here"] = "Extract here", ["tb.hereTip"] = "Extract next to the archive",
            ["tb.test"] = "Test", ["tb.testTip"] = "Check the archive for errors",
            ["tb.delete"] = "Delete", ["tb.deleteTip"] = "Delete the selected files from the archive",
            ["tb.info"] = "Info", ["tb.infoTip"] = "Archive information",
            ["tb.bench"] = "Benchmark", ["tb.benchTip"] = "Measure how fast your PC compresses",
            ["tb.settings"] = "Settings",
            ["tb.up"] = "Up one folder",
            ["tb.search"] = "Search in archive",
            ["tb.readonly"] = "RAR and split archives can only be read and extracted (the RAR format is owned by RARLAB).",

            ["home.sub"] = "Drop an archive here to open it, or files and folders to compress them.",
            ["home.open"] = "Open archive", ["home.compress"] = "Create archive", ["home.recent"] = "Recent",

            ["col.name"] = "Name", ["col.size"] = "Size", ["col.packed"] = "Packed", ["col.ratio"] = "Ratio", ["col.type"] = "Type", ["col.modified"] = "Modified",

            ["cm.open"] = "Open", ["cm.extractTo"] = "Extract to…", ["cm.extractHere"] = "Extract next to the archive",
            ["cm.rename"] = "Rename", ["cm.delete"] = "Delete", ["cm.copyName"] = "Copy path",

            ["st.ready"] = "Ready", ["st.opening"] = "Opening…", ["st.extracted"] = "Extracted ✓",
            ["st.selected"] = "{0} selected  ·  {1}",
            ["st.summary"] = "{0:N0} files  ·  {1} unpacked  ·  {2} archive",
            ["st.ratio"] = "{0}% ratio",
            ["st.search"] = "results for “{0}”",
            ["badge.solid"] = "Solid", ["badge.encrypted"] = "Encrypted", ["badge.volumes"] = "Split", ["badge.readonly"] = "Read-only",

            ["drop.add"] = "Drop to add to {0}", ["drop.open"] = "Drop to open this archive", ["drop.compress"] = "Drop to compress",
            ["dlg.archives"] = "Archives", ["dlg.all"] = "All files",

            ["cmp.title"] = "Create archive", ["cmp.items"] = "{0} item(s)  ·  {1}",
            ["cmp.archive"] = "Archive", ["cmp.compression"] = "Compression", ["cmp.format"] = "Format", ["cmp.level"] = "Level",
            ["cmp.method"] = "Method", ["cmp.threads"] = "CPU threads", ["cmp.threadsAuto"] = "Automatic (all)",
            ["cmp.split"] = "Split into parts", ["cmp.noSplit"] = "Don't split",
            ["cmp.fmt7z"] = "best compression", ["cmp.fmtZip"] = "opens everywhere",
            ["cmp.password"] = "Password", ["cmp.pw"] = "Password", ["cmp.pw2"] = "Repeat password",
            ["cmp.pwMismatch"] = "The passwords don't match.",
            ["cmp.encNames"] = "Also hide the file names (needs the password to even see the contents)",
            ["cmp.pwHint"] = "AES-256 encryption. Leave empty for no password. A forgotten password can't be recovered.",
            ["cmp.options"] = "Options", ["cmp.solid"] = "Solid archive (smaller, best for many small files)",
            ["cmp.sfx"] = "Self-extracting archive (.exe – opens without any program)",
            ["cmp.delete"] = "Delete the original files after compressing",
            ["cmp.go"] = "Compress", ["cmp.filter"] = "Archive",
            ["cmp.badPath"] = "Please enter a valid archive path.",
            ["cmp.exists"] = "This archive already exists", ["cmp.exUpdate"] = "Add to it", ["cmp.exReplace"] = "Replace it",
            ["cmp.files"] = "Files…", ["cmp.folder"] = "Folder…",
            ["lvl.0"] = "Store (no compression)", ["lvl.1"] = "Fastest", ["lvl.3"] = "Fast", ["lvl.5"] = "Normal", ["lvl.7"] = "Maximum", ["lvl.9"] = "Ultra",

            ["ext.title"] = "Extract files", ["ext.selected"] = "{0} selected item(s)", ["ext.all"] = "{0:N0} files, {1}",
            ["ext.dest"] = "Destination folder", ["ext.here"] = "Next to the archive", ["ext.desktop"] = "Desktop", ["ext.downloads"] = "Downloads", ["ext.documents"] = "Documents",
            ["ext.sub"] = "Put everything in a new folder “{0}”", ["ext.overwrite"] = "Existing files",
            ["ext.open"] = "Open the folder when done", ["ext.go"] = "Extract", ["ext.badPath"] = "Please choose a valid folder.",
            ["ow.ask"] = "Ask me", ["ow.all"] = "Overwrite", ["ow.skip"] = "Skip", ["ow.rename"] = "Keep both",
            ["ow.title"] = "Some files already exist", ["ow.sub"] = "Files with the same names are already in\n{0}",

            ["pw.title"] = "Password needed", ["pw.sub"] = "“{0}” is encrypted. Enter its password.", ["pw.wrong"] = "Wrong password. Try again.", ["pw.show"] = "Show",

            ["prog.elapsed"] = "Elapsed", ["prog.remaining"] = "Remaining", ["prog.speed"] = "Speed",
            ["prog.pause"] = "Pause", ["prog.resume"] = "Resume", ["prog.paused"] = "Paused", ["prog.background"] = "Background",
            ["prog.cancelQ"] = "Stop this operation?", ["prog.cancelSub"] = "Files that weren't finished will be removed.", ["prog.cancelling"] = "Stopping…",

            ["op.compressing"] = "Compressing", ["op.extracting"] = "Extracting", ["op.testing"] = "Testing", ["op.adding"] = "Adding files",
            ["op.deleting"] = "Deleting", ["op.opening"] = "Opening", ["op.preparing"] = "Preparing files",
            ["op.compressFailed"] = "Compression failed", ["op.extractFailed"] = "Extraction failed", ["op.addFailed"] = "Couldn't add the files",
            ["op.deleteFailed"] = "Couldn't delete", ["op.warnings"] = "Finished with warnings",
            ["op.warningsSub"] = "Some files couldn't be read or were in use and were skipped.",
            ["test.ok"] = "No errors found", ["test.okSub"] = "All {0:N0} files in “{1}” are OK.", ["test.bad"] = "The archive has errors",
            ["del.title"] = "Delete {0} item(s) from the archive?", ["del.sub"] = "They are removed from the archive permanently.",
            ["ren.title"] = "Rename", ["ren.sub"] = "New name:", ["ren.failed"] = "Couldn't rename",

            ["info.title"] = "Archive info", ["info.type"] = "Format", ["info.archiveSize"] = "Archive size", ["info.files"] = "Files", ["info.folders"] = "Folders",
            ["info.unpacked"] = "Unpacked size", ["info.ratio"] = "Ratio", ["info.solid"] = "Solid", ["info.encrypted"] = "Encrypted",
            ["info.encNames"] = "Yes, including file names", ["info.encFiles"] = "Yes", ["info.volumes"] = "Split archive", ["info.method"] = "Method", ["info.comment"] = "Comment",

            ["set.title"] = "Settings", ["set.appearance"] = "Appearance", ["set.theme"] = "Theme", ["set.system"] = "Same as Windows", ["set.dark"] = "Dark", ["set.light"] = "Light",
            ["set.language"] = "Language", ["set.langSystem"] = "Same as Windows", ["set.restart"] = "The new language is used the next time ModRar opens.",
            ["set.defaults"] = "Defaults", ["set.openAfter"] = "Open the folder after extracting",
            ["set.integration"] = "Windows integration", ["set.ctx"] = "Right-click menu in File Explorer (Compress / Extract)",
            ["set.assoc"] = "Open archives with ModRar when double-clicked", ["set.apply"] = "Apply",
            ["set.adminNote"] = "Windows asks for administrator permission to change these.",
            ["set.applied"] = "Done", ["set.notApplied"] = "Not changed",
            ["set.defaultApps"] = "Choose default apps in Windows",
            ["set.classic"] = "Show the full right-click menu directly (Windows 11)",
            ["set.classicSub"] = "Windows 11 hides app commands under “Show more options”. This brings back the classic menu, so ModRar is one click away. You can switch it back any time.",
            ["set.explorerQ"] = "Restart File Explorer now?", ["set.explorerSub"] = "The menu changes after File Explorer restarts (open folders will close).",
            ["set.later"] = "Later", ["set.restartExplorer"] = "Restart now",
            ["set.about"] = "About", ["set.engine"] = "Engine: 7-Zip {0} by Igor Pavlov",
            ["set.license"] = "ModRar is free. The 7-Zip engine is free software under the GNU LGPL (with the unRAR restriction: it can extract RAR archives but not create them).",

            ["bench.title"] = "Benchmark", ["bench.sub"] = "Measures how fast this PC compresses and extracts with all {0} CPU threads.",
            ["bench.compress"] = "Compression", ["bench.decompress"] = "Extraction", ["bench.rating"] = "Total rating",
            ["bench.hint"] = "Takes about half a minute. Close other heavy programs for a fair result.",
            ["bench.running"] = "Running… keep your PC idle for a moment.", ["bench.done"] = "Finished.", ["bench.start"] = "Start",

            ["ctx.add"] = "Add to archive…", ["ctx.add7z"] = "Compress to 7z", ["ctx.addzip"] = "Compress to ZIP",
            ["ctx.extractMenu"] = "Extract with ModRar",
            ["ctx.open"] = "Open with ModRar", ["ctx.here"] = "Extract here", ["ctx.folder"] = "Extract to a new folder",
            ["ctx.to"] = "Extract files…", ["ctx.test"] = "Test archive", ["ctx.progid"] = "Archive",
            ["setup.title"] = "ModRar Setup", ["setup.version"] = "Version {0}",
            ["setup.welcome"] = "A fast, modern archive manager. Opens RAR, ZIP, 7Z, TAR, ISO and more, creates 7Z and ZIP archives, and adds Compress / Extract to the right-click menu.",
            ["setup.next"] = "Next", ["setup.back"] = "Back", ["setup.install"] = "Install", ["setup.finish"] = "Finish",
            ["setup.where"] = "Where should ModRar be installed?", ["setup.whereSub"] = "You can change the folder. No internet connection is needed.",
            ["setup.space"] = "Needs {0}  ·  {1} free on this drive",
            ["setup.options"] = "Options",
            ["setup.ctx"] = "Add Compress / Extract to the right-click menu", ["setup.assoc"] = "Open archives with ModRar when double-clicked",
            ["setup.desktop"] = "Create a desktop shortcut", ["setup.launch"] = "Start ModRar now",
            ["setup.installing"] = "Installing ModRar…",
            ["setup.done"] = "ModRar is ready", ["setup.doneSub"] = "Find it in the Start menu. Right-click any file or archive to compress or extract it.",
            ["setup.doneSub11"] = "Find it in the Start menu. In File Explorer, right-click a file → “Show more options” for the ModRar commands (or switch on the full menu in ModRar's Settings).",
            ["setup.badDir"] = "Please choose a valid folder.",
            ["setup.running"] = "ModRar is open", ["setup.runningSub"] = "It has to be closed to update it.", ["setup.closeIt"] = "Close ModRar",
            ["setup.failed"] = "Installation failed", ["setup.noPayload"] = "The installer is damaged. Download it again.",
            ["setup.stepShortcuts"] = "Creating shortcuts…", ["setup.stepShell"] = "Adding to File Explorer…", ["setup.stepRegistry"] = "Registering…",
            ["un.title"] = "Uninstall ModRar", ["un.q"] = "Remove ModRar?",
            ["un.sub"] = "ModRar, its right-click menus, file associations, shortcuts and settings will be removed completely. Your archives stay where they are.",
            ["un.go"] = "Uninstall", ["un.removing"] = "Removing ModRar…", ["un.done"] = "ModRar was removed.",
        };

        static readonly Dictionary<string, string> Tr = new Dictionary<string, string>
        {
            ["app.desc"] = "Hızlı ve modern arşiv yöneticisi: RAR, ZIP, 7Z, TAR, GZ, ISO ve daha fazlasını açar; 7Z, ZIP ve TAR arşivleri oluşturur.",
            ["btn.ok"] = "Tamam", ["btn.cancel"] = "İptal", ["btn.yes"] = "Evet", ["btn.no"] = "Hayır", ["btn.close"] = "Kapat", ["btn.browse"] = "Gözat",
            ["type.folder"] = "Klasör", ["type.file"] = "Dosya",

            ["err.engine"] = "Sıkıştırma motoru bulunamadı",
            ["err.engineSub"] = "ModRar'ın Engine klasörü (7z.exe / 7z.dll) yok. Düzeltmek için ModRar'ı yeniden kurun.",
            ["err.unknown"] = "Bilinmeyen hata.",
            ["err.unexpected"] = "Bir şeyler ters gitti",
            ["err.open"] = "Arşiv açılamadı",
            ["err.notArchive"] = "Bu dosya bir arşiv değil ya da bozuk.",

            ["tb.open"] = "Aç", ["tb.openTip"] = "Arşiv aç",
            ["tb.compress"] = "Sıkıştır", ["tb.compressTip"] = "Dosya veya klasörden yeni arşiv oluştur",
            ["tb.add"] = "Ekle", ["tb.addTip"] = "Bu arşive dosya ekle",
            ["tb.extract"] = "Çıkart", ["tb.extractTip"] = "Seçtiğin bir klasöre çıkart",
            ["tb.here"] = "Buraya çıkart", ["tb.hereTip"] = "Arşivin yanına çıkart",
            ["tb.test"] = "Test et", ["tb.testTip"] = "Arşivde hata var mı kontrol et",
            ["tb.delete"] = "Sil", ["tb.deleteTip"] = "Seçili dosyaları arşivden sil",
            ["tb.info"] = "Bilgi", ["tb.infoTip"] = "Arşiv bilgileri",
            ["tb.bench"] = "Hız testi", ["tb.benchTip"] = "Bilgisayarının sıkıştırma hızını ölç",
            ["tb.settings"] = "Ayarlar",
            ["tb.up"] = "Bir üst klasör",
            ["tb.search"] = "Arşivde ara",
            ["tb.readonly"] = "RAR ve parçalı arşivler sadece okunabilir ve çıkartılabilir (RAR formatı RARLAB'a aittir).",

            ["home.sub"] = "Açmak için bir arşivi, sıkıştırmak için dosya ve klasörleri buraya bırak.",
            ["home.open"] = "Arşiv aç", ["home.compress"] = "Arşiv oluştur", ["home.recent"] = "Son açılanlar",

            ["col.name"] = "Ad", ["col.size"] = "Boyut", ["col.packed"] = "Sıkıştırılmış", ["col.ratio"] = "Oran", ["col.type"] = "Tür", ["col.modified"] = "Değiştirilme",

            ["cm.open"] = "Aç", ["cm.extractTo"] = "Şuraya çıkart…", ["cm.extractHere"] = "Arşivin yanına çıkart",
            ["cm.rename"] = "Yeniden adlandır", ["cm.delete"] = "Sil", ["cm.copyName"] = "Yolu kopyala",

            ["st.ready"] = "Hazır", ["st.opening"] = "Açılıyor…", ["st.extracted"] = "Çıkartıldı ✓",
            ["st.selected"] = "{0} seçili  ·  {1}",
            ["st.summary"] = "{0:N0} dosya  ·  açılmış {1}  ·  arşiv {2}",
            ["st.ratio"] = "%{0} oran",
            ["st.search"] = "“{0}” sonuçları",
            ["badge.solid"] = "Katı", ["badge.encrypted"] = "Şifreli", ["badge.volumes"] = "Parçalı", ["badge.readonly"] = "Salt okunur",

            ["drop.add"] = "{0} arşivine eklemek için bırak", ["drop.open"] = "Bu arşivi açmak için bırak", ["drop.compress"] = "Sıkıştırmak için bırak",
            ["dlg.archives"] = "Arşivler", ["dlg.all"] = "Tüm dosyalar",

            ["cmp.title"] = "Arşiv oluştur", ["cmp.items"] = "{0} öğe  ·  {1}",
            ["cmp.archive"] = "Arşiv", ["cmp.compression"] = "Sıkıştırma", ["cmp.format"] = "Format", ["cmp.level"] = "Seviye",
            ["cmp.method"] = "Yöntem", ["cmp.threads"] = "İşlemci çekirdeği", ["cmp.threadsAuto"] = "Otomatik (hepsi)",
            ["cmp.split"] = "Parçalara böl", ["cmp.noSplit"] = "Bölme",
            ["cmp.fmt7z"] = "en iyi sıkıştırma", ["cmp.fmtZip"] = "her yerde açılır",
            ["cmp.password"] = "Şifre", ["cmp.pw"] = "Şifre", ["cmp.pw2"] = "Şifre tekrar",
            ["cmp.pwMismatch"] = "Şifreler uyuşmuyor.",
            ["cmp.encNames"] = "Dosya adlarını da gizle (içeriği görmek için bile şifre gerekir)",
            ["cmp.pwHint"] = "AES-256 şifreleme. Şifresiz için boş bırak. Unutulan şifre kurtarılamaz.",
            ["cmp.options"] = "Seçenekler", ["cmp.solid"] = "Katı arşiv (daha küçük, çok sayıda küçük dosya için en iyisi)",
            ["cmp.sfx"] = "Kendi kendini açan arşiv (.exe – hiçbir program olmadan açılır)",
            ["cmp.delete"] = "Sıkıştırdıktan sonra orijinal dosyaları sil",
            ["cmp.go"] = "Sıkıştır", ["cmp.filter"] = "Arşiv",
            ["cmp.badPath"] = "Lütfen geçerli bir arşiv yolu gir.",
            ["cmp.exists"] = "Bu arşiv zaten var", ["cmp.exUpdate"] = "İçine ekle", ["cmp.exReplace"] = "Değiştir",
            ["cmp.files"] = "Dosyalar…", ["cmp.folder"] = "Klasör…",
            ["lvl.0"] = "Sadece paketle (sıkıştırma yok)", ["lvl.1"] = "En hızlı", ["lvl.3"] = "Hızlı", ["lvl.5"] = "Normal", ["lvl.7"] = "Maksimum", ["lvl.9"] = "Ultra",

            ["ext.title"] = "Dosyaları çıkart", ["ext.selected"] = "{0} seçili öğe", ["ext.all"] = "{0:N0} dosya, {1}",
            ["ext.dest"] = "Hedef klasör", ["ext.here"] = "Arşivin yanı", ["ext.desktop"] = "Masaüstü", ["ext.downloads"] = "İndirilenler", ["ext.documents"] = "Belgeler",
            ["ext.sub"] = "Hepsini yeni bir “{0}” klasörüne koy", ["ext.overwrite"] = "Var olan dosyalar",
            ["ext.open"] = "Bitince klasörü aç", ["ext.go"] = "Çıkart", ["ext.badPath"] = "Lütfen geçerli bir klasör seç.",
            ["ow.ask"] = "Bana sor", ["ow.all"] = "Üzerine yaz", ["ow.skip"] = "Atla", ["ow.rename"] = "İkisini de tut",
            ["ow.title"] = "Bazı dosyalar zaten var", ["ow.sub"] = "Aynı adlı dosyalar zaten burada var:\n{0}",

            ["pw.title"] = "Şifre gerekli", ["pw.sub"] = "“{0}” şifreli. Şifresini gir.", ["pw.wrong"] = "Şifre yanlış. Tekrar dene.", ["pw.show"] = "Göster",

            ["prog.elapsed"] = "Geçen", ["prog.remaining"] = "Kalan", ["prog.speed"] = "Hız",
            ["prog.pause"] = "Duraklat", ["prog.resume"] = "Devam et", ["prog.paused"] = "Duraklatıldı", ["prog.background"] = "Arka plan",
            ["prog.cancelQ"] = "Bu işlem durdurulsun mu?", ["prog.cancelSub"] = "Bitmemiş dosyalar silinecek.", ["prog.cancelling"] = "Durduruluyor…",

            ["op.compressing"] = "Sıkıştırılıyor", ["op.extracting"] = "Çıkartılıyor", ["op.testing"] = "Test ediliyor", ["op.adding"] = "Dosyalar ekleniyor",
            ["op.deleting"] = "Siliniyor", ["op.opening"] = "Açılıyor", ["op.preparing"] = "Dosyalar hazırlanıyor",
            ["op.compressFailed"] = "Sıkıştırma başarısız", ["op.extractFailed"] = "Çıkartma başarısız", ["op.addFailed"] = "Dosyalar eklenemedi",
            ["op.deleteFailed"] = "Silinemedi", ["op.warnings"] = "Uyarılarla tamamlandı",
            ["op.warningsSub"] = "Bazı dosyalar okunamadı ya da kullanımdaydı, atlandı.",
            ["test.ok"] = "Hata bulunamadı", ["test.okSub"] = "“{1}” içindeki {0:N0} dosyanın hepsi sağlam.", ["test.bad"] = "Arşivde hatalar var",
            ["del.title"] = "{0} öğe arşivden silinsin mi?", ["del.sub"] = "Arşivden kalıcı olarak silinirler.",
            ["ren.title"] = "Yeniden adlandır", ["ren.sub"] = "Yeni ad:", ["ren.failed"] = "Yeniden adlandırılamadı",

            ["info.title"] = "Arşiv bilgisi", ["info.type"] = "Format", ["info.archiveSize"] = "Arşiv boyutu", ["info.files"] = "Dosya", ["info.folders"] = "Klasör",
            ["info.unpacked"] = "Açılmış boyut", ["info.ratio"] = "Oran", ["info.solid"] = "Katı", ["info.encrypted"] = "Şifreli",
            ["info.encNames"] = "Evet, dosya adları dahil", ["info.encFiles"] = "Evet", ["info.volumes"] = "Parçalı arşiv", ["info.method"] = "Yöntem", ["info.comment"] = "Açıklama",

            ["set.title"] = "Ayarlar", ["set.appearance"] = "Görünüm", ["set.theme"] = "Tema", ["set.system"] = "Windows ile aynı", ["set.dark"] = "Koyu", ["set.light"] = "Açık",
            ["set.language"] = "Dil", ["set.langSystem"] = "Windows ile aynı", ["set.restart"] = "Yeni dil ModRar bir dahaki açılışta kullanılır.",
            ["set.defaults"] = "Varsayılanlar", ["set.openAfter"] = "Çıkarttıktan sonra klasörü aç",
            ["set.integration"] = "Windows entegrasyonu", ["set.ctx"] = "Dosya Gezgini sağ tık menüsü (Sıkıştır / Çıkart)",
            ["set.assoc"] = "Arşivlere çift tıklayınca ModRar ile aç", ["set.apply"] = "Uygula",
            ["set.adminNote"] = "Bunları değiştirmek için Windows yönetici izni ister.",
            ["set.applied"] = "Tamam", ["set.notApplied"] = "Değiştirilmedi",
            ["set.defaultApps"] = "Windows'ta varsayılan uygulamaları seç",
            ["set.classic"] = "Tam sağ tık menüsünü doğrudan göster (Windows 11)",
            ["set.classicSub"] = "Windows 11 uygulama komutlarını “Daha fazla seçenek göster”in altına saklar. Bu, klasik menüyü geri getirir; ModRar tek tık uzakta olur. İstediğin zaman geri alabilirsin.",
            ["set.explorerQ"] = "Dosya Gezgini şimdi yeniden başlatılsın mı?", ["set.explorerSub"] = "Menü, Dosya Gezgini yeniden başlayınca değişir (açık klasörler kapanır).",
            ["set.later"] = "Sonra", ["set.restartExplorer"] = "Şimdi yeniden başlat",
            ["set.about"] = "Hakkında", ["set.engine"] = "Motor: 7-Zip {0}, Igor Pavlov",
            ["set.license"] = "ModRar ücretsizdir. 7-Zip motoru GNU LGPL lisanslı özgür yazılımdır (unRAR kısıtlamasıyla: RAR arşivlerini açabilir ama oluşturamaz).",

            ["bench.title"] = "Hız testi", ["bench.sub"] = "Bu bilgisayarın {0} işlemci çekirdeğinin hepsiyle ne kadar hızlı sıkıştırıp açtığını ölçer.",
            ["bench.compress"] = "Sıkıştırma", ["bench.decompress"] = "Çıkartma", ["bench.rating"] = "Toplam puan",
            ["bench.hint"] = "Yaklaşık yarım dakika sürer. Adil sonuç için ağır programları kapat.",
            ["bench.running"] = "Çalışıyor… bir süre bilgisayarı kullanma.", ["bench.done"] = "Bitti.", ["bench.start"] = "Başlat",

            ["ctx.add"] = "Arşive ekle…", ["ctx.add7z"] = "7z olarak sıkıştır", ["ctx.addzip"] = "ZIP olarak sıkıştır",
            ["ctx.extractMenu"] = "ModRar ile çıkart",
            ["ctx.open"] = "ModRar ile aç", ["ctx.here"] = "Buraya çıkart", ["ctx.folder"] = "Yeni klasöre çıkart",
            ["ctx.to"] = "Dosyaları çıkart…", ["ctx.test"] = "Arşivi test et", ["ctx.progid"] = "Arşiv",
            ["setup.title"] = "ModRar Kurulumu", ["setup.version"] = "Sürüm {0}",
            ["setup.welcome"] = "Hızlı ve modern bir arşiv yöneticisi. RAR, ZIP, 7Z, TAR, ISO ve daha fazlasını açar, 7Z ve ZIP arşivleri oluşturur, sağ tık menüsüne Sıkıştır / Çıkart ekler.",
            ["setup.next"] = "İleri", ["setup.back"] = "Geri", ["setup.install"] = "Kur", ["setup.finish"] = "Bitir",
            ["setup.where"] = "ModRar nereye kurulsun?", ["setup.whereSub"] = "Klasörü değiştirebilirsin. İnternet bağlantısı gerekmez.",
            ["setup.space"] = "Gereken: {0}  ·  Bu sürücüde boş: {1}",
            ["setup.options"] = "Seçenekler",
            ["setup.ctx"] = "Sağ tık menüsüne Sıkıştır / Çıkart ekle", ["setup.assoc"] = "Arşivlere çift tıklayınca ModRar ile aç",
            ["setup.desktop"] = "Masaüstüne kısayol oluştur", ["setup.launch"] = "ModRar'ı şimdi başlat",
            ["setup.installing"] = "ModRar kuruluyor…",
            ["setup.done"] = "ModRar hazır", ["setup.doneSub"] = "Başlat menüsünde bulabilirsin. Sıkıştırmak ya da çıkartmak için herhangi bir dosyaya sağ tıkla.",
            ["setup.doneSub11"] = "Başlat menüsünde bulabilirsin. Dosya Gezgini'nde dosyaya sağ tık → “Daha fazla seçenek göster” ile ModRar komutları çıkar (ya da ModRar Ayarları'ndan tam menüyü aç).",
            ["setup.badDir"] = "Lütfen geçerli bir klasör seç.",
            ["setup.running"] = "ModRar açık", ["setup.runningSub"] = "Güncellemek için kapatılması gerekiyor.", ["setup.closeIt"] = "ModRar'ı kapat",
            ["setup.failed"] = "Kurulum başarısız", ["setup.noPayload"] = "Kurulum dosyası bozuk. Tekrar indir.",
            ["setup.stepShortcuts"] = "Kısayollar oluşturuluyor…", ["setup.stepShell"] = "Dosya Gezgini'ne ekleniyor…", ["setup.stepRegistry"] = "Kaydediliyor…",
            ["un.title"] = "ModRar'ı kaldır", ["un.q"] = "ModRar kaldırılsın mı?",
            ["un.sub"] = "ModRar, sağ tık menüleri, dosya ilişkilendirmeleri, kısayolları ve ayarları tamamen silinecek. Arşivlerin oldukları yerde kalır.",
            ["un.go"] = "Kaldır", ["un.removing"] = "ModRar kaldırılıyor…", ["un.done"] = "ModRar kaldırıldı.",
        };
    }
}
