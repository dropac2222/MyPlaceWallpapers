namespace MyPlace.Core.Localization;

/// <summary>Политика конфиденциальности и соглашение простыми словами.</summary>
public static class LegalTexts
{
    public static string Privacy(string language) => language switch { "uk" => PrivacyUk, "en" => PrivacyEn, _ => PrivacyRu };
    public static string Agreement(string language) => language switch { "uk" => AgreementUk, "en" => AgreementEn, _ => AgreementRu };

    private const string PrivacyRu =
        "• Регистрации нет. Телеметрии, рекламы и сообщений об установке нет.\n\n" +
        "• Настройки, копии ваших фото и видео, история показов и журнал ошибок хранятся только на вашем компьютере (по умолчанию в «Документы\\MyPlaceWallpapers»). Мы их не получаем.\n\n" +
        "• Местоположение берётся из Windows, только если это разрешено. Хранится с точностью около километра, точный домашний адрес не определяется и не сохраняется. Это можно выключить и выбрать пункт вручную.\n\n" +
        "• Для погоды в сервис Open-Meteo отправляются только округлённые координаты. При поиске города отправляется набранное название. Как и любой сайт, сервис видит ваш IP-адрес. Погоду можно выключить.\n\n" +
        "• Фото и видео никуда не отправляются.\n\n" +
        "• Дополнения — это сторонние программы. Они имеют те же права, что и вы, и могут сами передавать данные. Эта политика на них не распространяется.\n\n" +
        "• Все данные можно удалить: Настройки → Конфиденциальность → «Удалить все данные MPW».";

    private const string PrivacyUk =
        "• Реєстрації немає. Телеметрії, реклами та повідомлень про встановлення немає.\n\n" +
        "• Налаштування, копії ваших фото та відео, історія показів і журнал помилок зберігаються лише на вашому комп'ютері (типово в «Документи\\MyPlaceWallpapers»). Ми їх не отримуємо.\n\n" +
        "• Місцезнаходження береться з Windows, лише якщо це дозволено. Зберігається з точністю близько кілометра, точна домашня адреса не визначається й не зберігається. Це можна вимкнути та вибрати пункт вручну.\n\n" +
        "• Для погоди в сервіс Open-Meteo надсилаються лише округлені координати. Під час пошуку міста надсилається набрана назва. Як і будь-який сайт, сервіс бачить вашу IP-адресу. Погоду можна вимкнути.\n\n" +
        "• Фото та відео нікуди не надсилаються.\n\n" +
        "• Доповнення — це сторонні програми. Вони мають ті самі права, що й ви, і можуть самі передавати дані. Ця політика на них не поширюється.\n\n" +
        "• Усі дані можна видалити: Налаштування → Конфіденційність → «Видалити всі дані MPW».";

    private const string PrivacyEn =
        "• No registration. No telemetry, no ads, no installation reports.\n\n" +
        "• Settings, copies of your photos and videos, display history and the error log are stored only on your computer (by default in Documents\\MyPlaceWallpapers). We do not receive them.\n\n" +
        "• Location comes from Windows only if allowed. It is stored to about one kilometre; your exact home address is never determined or saved. You can turn it off and choose a place manually.\n\n" +
        "• For weather, only rounded coordinates are sent to the Open-Meteo service. City search sends the name you type. Like any website, the service sees your IP address. Weather can be turned off.\n\n" +
        "• Photos and videos are never uploaded.\n\n" +
        "• Add-ons are third-party programs. They have the same rights as you and may send data themselves. This policy does not cover them.\n\n" +
        "• You can delete everything: Settings → Privacy → “Delete all MPW data”.";

    private const string AgreementRu =
        "1. MyPlace Wallpapers бесплатна и предоставляется «как есть», без гарантий.\n\n" +
        "2. Вы сами отвечаете за то, что имеете право использовать добавляемые фото и видео и передавать их в Pack другим людям.\n\n" +
        "3. Pack и дополнения от других людей вы используете на свой риск. Программа не запускает файлы из Pack, но не является антивирусом. Дополнения — это программы: включайте только те, которым доверяете.\n\n" +
        "4. Держите резервные копии важных файлов. Разработчик не отвечает за потерю данных и другой ущерб в пределах, разрешённых законом.\n\n" +
        "5. Погоду предоставляет сторонний сервис Open-Meteo; она может быть неточной или недоступной.\n\n" +
        "6. Программу можно удалить в любой момент через «Параметры Windows → Приложения».";

    private const string AgreementUk =
        "1. MyPlace Wallpapers безкоштовна та надається «як є», без гарантій.\n\n" +
        "2. Ви самі відповідаєте за те, що маєте право використовувати додані фото та відео й передавати їх у Pack іншим людям.\n\n" +
        "3. Pack і доповнення від інших людей ви використовуєте на власний ризик. Програма не запускає файли з Pack, але не є антивірусом. Доповнення — це програми: вмикайте лише ті, яким довіряєте.\n\n" +
        "4. Майте резервні копії важливих файлів. Розробник не відповідає за втрату даних та іншу шкоду в межах, дозволених законом.\n\n" +
        "5. Погоду надає сторонній сервіс Open-Meteo; вона може бути неточною або недоступною.\n\n" +
        "6. Програму можна видалити будь-коли через «Параметри Windows → Програми».";

    private const string AgreementEn =
        "1. MyPlace Wallpapers is free and provided “as is”, without warranty.\n\n" +
        "2. You are responsible for having the right to use the photos and videos you add and to share them in Packs.\n\n" +
        "3. You use other people's Packs and add-ons at your own risk. The program never runs files from a Pack, but it is not an antivirus. Add-ons are programs: enable only those you trust.\n\n" +
        "4. Keep backups of important files. To the extent the law allows, the developer is not liable for data loss or other damage.\n\n" +
        "5. Weather comes from the third-party Open-Meteo service and may be inaccurate or unavailable.\n\n" +
        "6. You can uninstall the program at any time in Windows Settings → Apps.";
}
