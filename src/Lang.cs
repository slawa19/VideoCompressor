using System.Globalization;

// One process hosts one window. Language changes are disabled while a job is running.
static class Lang
{
    public static string DefaultFor(CultureInfo ui)
    {
        return ui.TwoLetterISOLanguageName == "ru" ? "ru" : "en";
    }

    public static string Code = DefaultFor(CultureInfo.CurrentUICulture);
    public static CultureInfo Culture
    {
        get { return CultureInfo.GetCultureInfo(Code == "ru" ? "ru-RU" : "en-US"); }
    }

    static string Pick(string en, string ru) { return Code == "ru" ? ru : en; }

    // Output files
    public static string LocalFolder { get { return Pick("Choose a folder on a local drive.", "Выберите папку на локальном диске."); } }
    public static string OverLimit { get { return Pick("Both attempts exceeded the limit. Increase the size in MB.", "Обе попытки превысили лимит. Увеличьте размер в МБ."); } }
    public static string AlreadyStarted { get { return Pick("This job has already started.", "Задание уже запускалось."); } }
    public static string TempTaken { get { return Pick("The temporary file name is already in use.", "Временное имя занято."); } }
    public static string Starting { get { return Pick("Starting compression", "Начало сжатия"); } }
    public static string Verifying { get { return Pick("Checking the output", "Проверка результата"); } }
    public static string CleanupFailed { get { return Pick("Could not delete the temporary file ", "Не удалось удалить временный файл "); } }
    public static string NoAttempts { get { return Pick("No compression attempts left.", "Исчерпаны попытки сжатия."); } }

    // Sizing
    public static string Plan { get { return Pick("{0}×{1}   ·   {2} fps   ·   {3}{4} kbps   ·   {5}", "{0}×{1}   ·   {2} fps   ·   {3}{4} кбит/с   ·   {5}"); } }
    public static string TooSmall { get { return Pick("The limit is too small for this video. Increase the size in MB.", "Для этого ролика лимит слишком мал. Увеличьте размер в МБ."); } }
    public static string InvalidLimit { get { return Pick("Enter a positive size in MB, such as 12.5.", "Введите положительный размер в МБ, например 12,5."); } }
    public static string AlreadyFits { get { return Pick("The file already fits. No new file will be created.", "Файл уже помещается. Сжатие и смена формата не нужны."); } }
    public static string TooWide { get { return Pick("The aspect ratio is too extreme for the supported frame sizes.", "Слишком вытянутый кадр для допустимых размеров видео."); } }
    public static string UnsupportedRatio { get { return Pick("Unsupported aspect ratio.", "Неподдерживаемые пропорции кадра."); } }

    // Encoding
    public static string SmallFrame { get { return Pick("The frame is too small for the NVENC profile.", "Слишком маленький кадр для профиля NVENC."); } }
    public static string MissingEncoder { get { return Pick("This FFmpeg build does not include ", "В установленной сборке FFmpeg нет "); } }
    public static string DriverError { get { return Pick("NVENC could not start. If you use an NVIDIA GPU, check its driver.", "Не удалось запустить NVENC. Если есть видеокарта NVIDIA, проверьте её драйвер."); } }
    public static string Compressing { get { return Pick("Compressing", "Сжатие"); } }
    public static string Finishing { get { return Pick("Finalizing MP4", "Завершение MP4"); } }
    public static string TimeLeft { get { return Pick("  ·  {0:0.##}×  ·  about {1:0} s left", "  ·  {0:0.##}×  ·  осталось ≈ {1:0} с"); } }
    public static string EncodingFailed { get { return Pick("FFmpeg could not finish. Check the input file and available disk space.", "FFmpeg не смог завершить сжатие. Проверьте файл и свободное место."); } }

    // Main window
    public static string Heading { get { return Pick("Compress video", "Сжатие видео"); } }
    public static string Drop { get { return Pick("Drop a video here", "Перетащите видео сюда"); } }
    public static string Formats { get { return Pick("MP4, MOV, MKV or WebM", "MP4, MOV, MKV или WebM"); } }
    public static string Browse { get { return Pick("Choose file", "Выбрать файл"); } }
    public static string MaxSize { get { return Pick("Maximum file size", "Максимальный размер"); } }
    public static string Codec { get { return Pick("Codec", "Кодек"); } }
    public static string LimitLabel { get { return Pick("Maximum file size in MB", "Максимальный размер в МБ"); } }
    public static string MB { get { return Pick("MB", "МБ"); } }
    public static string Bytes { get { return Pick("1 MB = 1,000,000 bytes", "1 МБ = 1 000 000 байт"); } }
    public static string ShowFolder { get { return Pick("Open folder", "Открыть папку"); } }
    public static string Details { get { return Pick("Details", "Подробности"); } }
    public static string Diagnostics { get { return Pick("Diagnostics", "Диагностика"); } }
    public static string Compress { get { return Pick("Compress", "Сжать"); } }

    // Setup
    public static string CheckingTools { get { return Pick("Checking FFmpeg and FFprobe…", "Проверка FFmpeg и FFprobe…"); } }
    public static string OnlyCodec { get { return Pick("This FFmpeg build only supports ", "В этой сборке FFmpeg доступен только "); } }
    public static string Setup { get { return Pick("FFmpeg setup", "Проверка FFmpeg"); } }
    public static string WindowsSetup { get { return Pick("Windows setup", "Проверка Windows"); } }
    public static string MissingFramework { get { return Pick("Could not load the .NET Framework component for reading video data.", "Не удалось загрузить компонент .NET Framework для чтения данных."); } }
    public static string AlreadyInstalled { get { return Pick("If FFmpeg is installed", "Если FFmpeg уже установлен"); } }
    public static string SelectBin { get { return Pick("Choose the bin folder containing ffmpeg.exe and ffprobe.exe from the same build. This selection lasts until you close the app.", "Укажите папку bin с файлами ffmpeg.exe и ffprobe.exe из одной сборки. Выбор действует до закрытия программы."); } }
    public static string RepairTools { get { return Pick("If files are missing or damaged", "Если компонентов нет или они повреждены"); } }
    public static string DownloadTools { get { return Pick("Get a full Windows x64 build from ffmpeg.org/download.html. Extract the entire archive, including all DLLs, then choose the bin folder.", "Скачайте полную сборку для Windows x64 с ffmpeg.org/download.html. Распакуйте архив целиком, включая DLL, и укажите папку bin."); } }
    public static string PathTip { get { return Pick("For automatic detection, add bin to PATH and restart the app.", "Для автоматического поиска добавьте bin в PATH и перезапустите приложение."); } }
    public static string SelectFolder { get { return Pick("Choose folder…", "Указать папку…"); } }
    public static string TrustedFolder { get { return Pick("Select a trusted folder containing ffmpeg.exe and ffprobe.exe", "Выберите доверенную папку с ffmpeg.exe и ffprobe.exe"); } }
    public static string RepairFramework { get { return Pick("Repair .NET Framework 4.8.1 through Windows Update or the Microsoft installer, then restart Video Compressor.", "Восстановите .NET Framework 4.8.1 через обновления Windows или установщик Microsoft. Затем запустите Video Compressor ещё раз."); } }
    public static string Retry { get { return Pick("Retry", "Повторить"); } }

    // Plan summary
    public static string Selected { get { return Pick("Selected", "Выбран"); } }
    public static string HevcHint { get { return Pick("Some players may not support HEVC", "Поддерживается не всеми плеерами"); } }
    public static string AvcHint { get { return Pick("Compatible with more players", "Широкая совместимость"); } }
    public static string Automatic { get { return Pick("Settings are calculated automatically", "Параметры подберутся автоматически"); } }
    public static string SaveNext { get { return Pick("The new file will be saved next to the original.", "Результат сохранится рядом с оригиналом в новом файле."); } }
    public static string AacRequired { get { return Pick("Audio requires the AAC encoder. Install a full build of FFmpeg.", "Для звука нужен кодировщик AAC. Установите полную сборку FFmpeg."); } }
    public static string FrameNeeds { get { return Pick("This frame size requires ", "Для этого кадра нужен "); } }
    public static string InstallFull { get { return Pick(". Install a full build of FFmpeg.", ". Установите полную сборку FFmpeg."); } }
    public static string ExtraTracks { get { return Pick("Extra tracks, chapters and subtitles will be removed. ", "Дополнительные дорожки, главы и субтитры не сохранятся. "); } }
    public static string Downmix { get { return Pick("Audio will be mixed down to stereo. ", "Звук будет сведён в стерео. "); } }
    public static string LowResolution { get { return Pick("Low resolution. ", "Низкое разрешение. "); } }
    public static string CpuNeeded { get { return Pick("Requires CPU encoding.", "Потребуется CPU."); } }
    public static string Video { get { return Pick("Video", "Видео"); } }
    public static string WithAudio { get { return Pick(" + AAC audio", " + звук AAC"); } }
    public static string WithoutAudio { get { return Pick(" without audio", " без звука"); } }
    public static string OriginalSafe { get { return Pick(". The original will stay unchanged.", ". Оригинал останется без изменений."); } }
    public static string CheckSize { get { return Pick("Check the size limit", "Проверьте размер"); } }
    public static string CheckBuild { get { return Pick("Check your FFmpeg build", "Проверьте сборку FFmpeg"); } }
    public static string NoHevc { get { return Pick("This FFmpeg build has no HEVC encoder.", "В этой сборке FFmpeg нет кодировщика HEVC."); } }
    public static string NoAvc { get { return Pick("This FFmpeg build has no H.264 encoder.", "В этой сборке FFmpeg нет кодировщика H.264."); } }
    public static string Cancel { get { return Pick("Cancel", "Отмена"); } }

    // File selection and progress
    public static string Filter { get { return Pick("Videos|*.mp4;*.mov;*.mkv;*.webm|All files|*.*", "Видео|*.mp4;*.mov;*.mkv;*.webm|Все файлы|*.*"); } }
    public static string Metadata { get { return Pick("{0:0.##} MB · {1} · {2:0}×{3:0} · {4:0.##} fps", "{0:0.##} МБ · {1} · {2:0}×{3:0} · {4:0.##} fps"); } }
    public static string OneFile { get { return Pick("Choose one file at a time.", "Выберите один файл."); } }
    public static string Analyzing { get { return Pick("Analyzing video…", "Анализ видео…"); } }
    public static string AnalysisCanceled { get { return Pick("Analysis canceled.", "Анализ отменён."); } }
    public static string Canceling { get { return Pick("Canceling…", "Отмена…"); } }
    public static string LowSpace { get { return Pick("Disk space is low. Continue?", "На диске мало свободного места. Продолжить?"); } }
    public static string OutputFolder { get { return Pick("Choose an output folder. ", "Выберите папку для результата. "); } }
    public static string CheckingNvenc { get { return Pick("Checking NVIDIA NVENC…", "Проверка NVIDIA NVENC…"); } }
    public static string NoNvenc { get { return Pick("NVENC is unavailable. Update your NVIDIA driver or install FFmpeg with ", "NVENC недоступен. Обновите драйвер NVIDIA или установите FFmpeg с "); } }
    public static string UseCpu { get { return Pick("\r\n\r\nUse ", "\r\n\r\nИспользовать "); } }
    public static string CpuSlower { get { return Pick(" on the CPU? This may take longer.", " на процессоре? Это может занять больше времени."); } }
    public static string SecondAttempt { get { return Pick("Attempt 2/2   ·   ", "Попытка 2/2   ·   "); } }
    public static string Done { get { return Pick("100%   ·   Done   ·   {0:0.######} MB   ·   {1}", "100%   ·   Готово   ·   {0:0.######} МБ   ·   {1}"); } }
    public static string Canceled { get { return Pick("Compression canceled.", "Сжатие отменено."); } }

    // Input validation
    public static string LocalFile { get { return Pick("Choose a file on a local drive.", "Выберите файл на локальном диске."); } }
    public static string UnavailableFile { get { return Pick("The file is empty or unavailable.", "Файл недоступен или пуст."); } }
    public static string ExcessMetadata { get { return Pick("The file contains too much metadata.", "Слишком много метаданных."); } }
    public static string ReadFailed { get { return Pick("Could not read the video. Check the file format and integrity.", "Не удалось прочитать видео. Проверьте формат и целостность файла."); } }
    public static string Rotation { get { return Pick("This rotation is not supported.", "Нестандартный поворот кадра не поддерживается."); } }
    public static string Mirrored { get { return Pick("Mirrored or distorted video is not supported.", "Зеркальное отражение или деформация кадра не поддерживается."); } }
    public static string NoVideo { get { return Pick("No video track with known dimensions was found.", "Не найден видеопоток с известными размерами."); } }
    public static string Hdr { get { return Pick("HDR and Dolby Vision are not supported yet. Choose an SDR video.", "HDR и Dolby Vision пока не поддерживаются. Выберите SDR-видео."); } }
    public static string PixelFormat { get { return Pick("Only 8-bit SDR video is supported. Input pixel format: ", "Поддерживается 8-битное SDR-видео. Формат кадра: "); } }
    public static string Interlaced { get { return Pick("Interlaced video is not supported yet.", "Чересстрочное видео пока не поддерживается."); } }
    public static string UnknownDuration { get { return Pick("Could not determine the video duration reliably.", "Не удалось надёжно определить длительность видео."); } }
    public static string UnknownFps { get { return Pick("Could not determine the frame rate.", "Не удалось определить частоту кадров."); } }

    // Output verification
    public static string Expected { get { return Pick("Expected: MP4, {0} {1}×{2}, SAR 1:1, no rotation, 4:2:0, {3}.\r\n", "Ожидалось: MP4, {0} {1}×{2}, SAR 1:1, без поворота, 4:2:0, {3}.\r\n"); } }
    public static string Actual { get { return Pick("Found: {4} bytes, {5}, {6} {7}×{8}, SAR {9}, rotation {10}°, {11}, audio {12}, channels {13}, extra tracks or chapters: {14}.\r\n", "Получено: {4} байт, {5}, {6} {7}×{8}, SAR {9}, поворот {10}°, {11}, звук {12}, каналов {13}, лишние дорожки или главы: {14}.\r\n"); } }
    public static string Durations { get { return Pick("Duration in seconds (input → output)\r\n", "Длительность в секундах (исходник → результат)\r\n"); } }
    public static string StreamDurations { get { return Pick("File: {15:0.###} → {16:0.###}\r\nVideo: {17:0.###} → {18:0.###}\r\nAudio: {19:0.###} → {20:0.###}", "Файл: {15:0.###} → {16:0.###}\r\nВидео: {17:0.###} → {18:0.###}\r\nЗвук: {19:0.###} → {20:0.###}"); } }
    public static string Silent { get { return Pick("no audio", "без звука"); } }
    public static string Mono { get { return Pick("mono AAC", "AAC моно"); } }
    public static string Stereo { get { return Pick("stereo AAC", "AAC стерео"); } }
    public static string No { get { return Pick("no", "нет"); } }
    public static string Yes { get { return Pick("yes", "да"); } }
    public static string VerifyFailed { get { return Pick("Output verification failed. No file was saved.", "Результат не прошёл проверку. Файл не сохранён."); } }

    // Dependencies
    public static string SplitTools { get { return Pick("FFmpeg and FFprobe are in different folders.", "FFmpeg и FFprobe находятся в разных папках."); } }
    public static string NoProbe { get { return Pick("Missing ffprobe.exe, required to analyze videos.", "Не найден ffprobe.exe для анализа видео."); } }
    public static string NoFfmpeg { get { return Pick("Missing ffmpeg.exe, required to compress videos.", "Не найден ffmpeg.exe для сжатия видео."); } }
    public static string NoTools { get { return Pick("Could not find ffmpeg.exe or ffprobe.exe.", "Не найдены ffmpeg.exe и ffprobe.exe."); } }
    public static string PathChecked { get { return Pick("Checked local folders in PATH. Both programs must be in the same folder.", "Проверены локальные папки из PATH. Оба файла нужны в одной папке."); } }
    public static string ProbeFailed { get { return Pick("Could not start ffprobe.exe.", "Не удалось запустить ffprobe.exe."); } }
    public static string InvalidProbe { get { return Pick("This ffprobe.exe file was not recognized as FFprobe.", "Файл ffprobe.exe не распознан как FFprobe."); } }
    public static string EncoderList { get { return Pick("Could not list FFmpeg encoders.", "Не удалось получить список кодировщиков FFmpeg."); } }
    public static string NoEncoders { get { return Pick("FFmpeg has no supported H.264 or HEVC encoder.", "В FFmpeg нет подходящих кодировщиков H.264 или HEVC."); } }
    public static string ContainerList { get { return Pick("Could not check FFmpeg output formats.", "Не удалось проверить форматы FFmpeg."); } }
    public static string NoMp4 { get { return Pick("This FFmpeg build cannot write MP4 files.", "Эта сборка FFmpeg не умеет записывать MP4."); } }
    public static string UnsupportedTools { get { return Pick("FFmpeg does not support the required video processing options.", "FFmpeg не поддерживает нужные параметры обработки видео."); } }
    public static string Checking { get { return Pick("Checking ", "Проверка "); } }
    public static string TimedOut { get { return Pick(" took longer than 10 seconds.", " заняла больше 10 секунд."); } }
    public static string LaunchFailed { get { return Pick("Windows could not start ", "Windows не смогла запустить "); } }
    public static string DllStart { get { return Pick("A DLL required by ", "Для запуска "); } }
    public static string DllMissing { get { return Pick(" is missing. Reinstall the complete FFmpeg package.", " не хватает библиотеки DLL. Восстановите полный комплект FFmpeg."); } }
}
