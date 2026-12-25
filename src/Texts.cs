namespace ScreenTranslate
{
    static class Texts
    {
        public const string AppName = "Перевод области";
        public const string TrayHintFormat = "Перевод области: {0}";
        public const string TrayHintPaused = "Перевод области: на паузе";

        public const string MenuUpdateFormat = "Вышла версия {0}: открыть страницу";
        public const string UpdateNoteFormat = "Вышла версия {0}. Страница загрузки открывается из меню значка.";
        public const string MenuPause = "Пауза";
        public const string MenuHistory = "История…";
        public const string MenuSettings = "Настройки…";
        public const string MenuExit = "Выход";

        public const string MenuCopyTranslation = "Копировать перевод";
        public const string MenuCopyOriginal = "Копировать оригинал";
        public const string MenuPin = "Закрепить и обновлять";
        public const string MenuUnpin = "Открепить";
        public const string MenuClose = "Закрыть";

        public const string SettingsTitle = "Перевод области: настройки";
        public const string SettingsTriggerHeading = "Чем выделять текст";
        public const string SettingsChange = "Изменить";
        public const string SettingsCancelChange = "Отмена";
        public const string SettingsDone = "Готово";
        public const string SettingsLanguagesHeading = "С какого языка и на какой";
        public const string SettingsLanguagesHint = "Слева языки, которые умеет читать Windows. Добавить: Параметры, «Время и язык», «Язык и регион».";
        public const string LanguageNotInstalledFormat = "{0} (не установлен)";
        public const string LanguageArrow = "→";
        public const string SettingsAutostart = "Запускать вместе с Windows";
        public const string SettingsPauseHeading = "Где не мешать";
        public const string SettingsPauseFullscreen = "Не срабатывать в играх и видео на весь экран";
        public const string SettingsPausedAppsPrompt = "Ещё программы: game.exe, photoshop.exe";
        public const string SettingsPausedAppsHint = "Там кнопка или клавиша работает как обычно. Имена через запятую, как в диспетчере задач.";
        public const string SettingsHowMouse = "Зажмите кнопку, обведите текст и отпустите. Короткий щелчок работает как обычно.";
        public const string SettingsHowKey = "Зажмите, обведите текст мышью и отпустите. Короткое нажатие работает как обычно.";
        public const string SettingsHowModifiers = "Зажмите клавиши, обведите текст мышью и отпустите.";
        public const string CapturePrompt = "Нажмите кнопку мыши или клавишу…";
        public const string CaptureMore = "…";
        public const string CaptureHint = "Подойдут боковые кнопки и колёсико мыши, клавиша или сочетание с Ctrl, Alt, Shift. Esc отменяет.";
        public const string CaptureNeedsMore = "Одной клавиши Ctrl, Alt или Shift мало: добавьте вторую или обычную клавишу.";
        public const string CaptureKeyNotAllowed = "Эта клавиша не подходит, выберите другую.";

        public const string HistoryTitle = "Перевод области: история";
        public const string HistoryEmpty = "Здесь появятся последние переводы";
        public const string HistoryHint = "Щелчок по строке копирует перевод. История хранится только на этом компьютере.";
        public const string HistoryClear = "Очистить";

        public const string TriggerBack = "Боковая кнопка «Назад»";
        public const string TriggerForward = "Боковая кнопка «Вперёд»";
        public const string TriggerMiddle = "Колёсико мыши (нажатие)";
        public const string KeyJoin = " + ";
        public const string KeyFallbackFormat = "Клавиша {0}";

        public const string Translating = "Перевожу…";
        public const string Copied = "Скопировано";
        public const string NoText = "Текст не найден";
        public const string AlreadyTranslated = "Этот текст уже на языке перевода";
        public const string TranslatorUnavailable = "Переводчик не отвечает. Проверьте интернет";
        public const string NoOcrLanguageFormat = "В Windows не установлен язык распознавания: {0}";
        public const string AreaTooLarge = "Область слишком большая";
        public const string UnexpectedError = "Не получилось перевести";
        public const string HookFailed = "Не удалось подключиться к мыши или клавиатуре. Программа закроется.";
    }
}
