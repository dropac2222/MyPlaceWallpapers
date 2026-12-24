; Установщик MyPlace Wallpapers (Inno Setup 6)
#ifndef AppVersion
  #define AppVersion "0.1.1"
#endif
#define AppExe "MyPlaceWallpapers.exe"

[Setup]
AppId={{6B0E3D5C-3A55-4B1E-9C57-4D2B7A1E8F10}
AppName=MyPlace Wallpapers
AppVersion={#AppVersion}
AppVerName=MyPlace Wallpapers {#AppVersion}
DefaultDirName={autopf}\MyPlace Wallpapers
DisableDirPage=no
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
AppMutex=MyPlaceWallpapers.SingleInstance
ShowLanguageDialog=no
UninstallDisplayIcon={app}\{#AppExe}
OutputDir=..\output
OutputBaseFilename=MyPlaceWallpapers-Setup-{#AppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"; LicenseFile: "license-en.txt"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"; LicenseFile: "license-ru.txt"
Name: "uk"; MessagesFile: "compiler:Languages\Ukrainian.isl"; LicenseFile: "license-uk.txt"

[CustomMessages]
ru.LangTitle=Язык программы
ru.LangText=Выберите язык MyPlace Wallpapers.
ru.Custom=Пользовательский
ru.ColorTitle=Цвет оформления
ru.ColorText=Выберите цвет программы. Его можно изменить позже в настройках.
ru.Black=Чёрный
ru.White=Белый
ru.Blue=Синий
ru.Lilac=Сиреневый
ru.OwnColor=Свой цвет (например #3A7BD5):
ru.BadColor=Введите цвет в виде #RRGGBB, например #3A7BD5.
ru.Desktop=Ярлык на рабочем столе
ru.StartMenu=Ярлык в меню «Пуск»
ru.AutoStart=Запускать вместе с Windows
ru.DataKept=Программа удалена. Ваши фото, видео и настройки MPW остались в папке «Документы\MyPlaceWallpapers» (или там, куда вы перенесли библиотеку). Удалите эту папку сами, если она не нужна.
uk.LangTitle=Мова програми
uk.LangText=Виберіть мову MyPlace Wallpapers.
uk.Custom=Користувацька
uk.ColorTitle=Колір оформлення
uk.ColorText=Виберіть колір програми. Його можна змінити пізніше в налаштуваннях.
uk.Black=Чорний
uk.White=Білий
uk.Blue=Синій
uk.Lilac=Бузковий
uk.OwnColor=Свій колір (наприклад #3A7BD5):
uk.BadColor=Введіть колір у вигляді #RRGGBB, наприклад #3A7BD5.
uk.Desktop=Ярлик на робочому столі
uk.StartMenu=Ярлик у меню «Пуск»
uk.AutoStart=Запускати разом із Windows
uk.DataKept=Програму видалено. Ваші фото, відео та налаштування MPW залишилися в папці «Документи\MyPlaceWallpapers» (або там, куди ви перенесли бібліотеку). Видаліть цю папку самі, якщо вона не потрібна.
en.LangTitle=Program language
en.LangText=Choose the language of MyPlace Wallpapers.
en.Custom=Custom
en.ColorTitle=Color
en.ColorText=Choose the program color. You can change it later in settings.
en.Black=Black
en.White=White
en.Blue=Blue
en.Lilac=Lilac
en.OwnColor=Custom color (for example #3A7BD5):
en.BadColor=Enter the color as #RRGGBB, for example #3A7BD5.
en.Desktop=Desktop shortcut
en.StartMenu=Start menu shortcut
en.AutoStart=Run when Windows starts
en.DataKept=The program has been removed. Your photos, videos and MPW settings remain in Documents\MyPlaceWallpapers (or wherever you moved the library). Delete that folder yourself if you do not need it.

[Tasks]
Name: "desktopicon"; Description: "{cm:Desktop}"
Name: "startmenu"; Description: "{cm:StartMenu}"
Name: "autostart"; Description: "{cm:AutoStart}"; Flags: unchecked

[Files]
Source: "..\publish\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autodesktop}\MyPlace Wallpapers"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon
Name: "{autoprograms}\MyPlace Wallpapers"; Filename: "{app}\{#AppExe}"; Tasks: startmenu

[Run]
Filename: "{app}\{#AppExe}"; Parameters: "--set-autostart on"; Flags: runasoriginaluser runhidden waituntilterminated; Tasks: autostart
Filename: "{app}\{#AppExe}"; Flags: nowait runasoriginaluser skipifsilent

[UninstallRun]
Filename: "{app}\{#AppExe}"; Parameters: "--uninstall-cleanup"; Flags: runhidden waituntilterminated; RunOnceId: "cleanup"

[UninstallDelete]
Type: files; Name: "{app}\install-defaults.json"

[Code]
var
  LangPage, ColorPage: TWizardPage;
  LangRadio: array[0..3] of TNewRadioButton;
  LangCombo: TNewComboBox;
  ColorRadio: array[0..4] of TNewRadioButton;
  ColorEdit: TNewEdit;

function AddRadio(Page: TWizardPage; Caption: String; Top: Integer): TNewRadioButton;
begin
  Result := TNewRadioButton.Create(Page);
  Result.Parent := Page.Surface;
  Result.Caption := Caption;
  Result.Top := ScaleY(Top);
  Result.Width := Page.SurfaceWidth;
  Result.Height := ScaleY(20);
end;

procedure LangClick(Sender: TObject);
begin
  LangCombo.Visible := LangRadio[3].Checked;
end;

procedure InitializeWizard;
var
  I, Start: Integer;
begin
  LangPage := CreateCustomPage(wpLicense, CustomMessage('LangTitle'), CustomMessage('LangText'));
  LangRadio[0] := AddRadio(LangPage, 'Русский', 0);
  LangRadio[1] := AddRadio(LangPage, 'Українська', 28);
  LangRadio[2] := AddRadio(LangPage, 'English', 56);
  LangRadio[3] := AddRadio(LangPage, CustomMessage('Custom'), 84);
  LangCombo := TNewComboBox.Create(LangPage);
  LangCombo.Parent := LangPage.Surface;
  LangCombo.Style := csDropDownList;
  LangCombo.Left := ScaleX(20);
  LangCombo.Top := ScaleY(112);
  LangCombo.Width := ScaleX(200);
  LangCombo.Items.Add('Русский');
  LangCombo.Items.Add('Українська');
  LangCombo.Items.Add('English');
  if ActiveLanguage = 'ru' then Start := 0
  else if ActiveLanguage = 'uk' then Start := 1
  else Start := 2;
  LangCombo.ItemIndex := Start;
  LangCombo.Visible := False;
  for I := 0 to 3 do LangRadio[I].OnClick := @LangClick;
  LangRadio[Start].Checked := True;

  ColorPage := CreateCustomPage(LangPage.ID, CustomMessage('ColorTitle'), CustomMessage('ColorText'));
  ColorRadio[0] := AddRadio(ColorPage, CustomMessage('Black'), 0);
  ColorRadio[1] := AddRadio(ColorPage, CustomMessage('White'), 28);
  ColorRadio[2] := AddRadio(ColorPage, CustomMessage('Blue'), 56);
  ColorRadio[3] := AddRadio(ColorPage, CustomMessage('Lilac'), 84);
  ColorRadio[4] := AddRadio(ColorPage, CustomMessage('OwnColor'), 112);
  ColorEdit := TNewEdit.Create(ColorPage);
  ColorEdit.Parent := ColorPage.Surface;
  ColorEdit.Left := ScaleX(20);
  ColorEdit.Top := ScaleY(140);
  ColorEdit.Width := ScaleX(120);
  ColorEdit.Text := '#3A7BD5';
  ColorRadio[0].Checked := True;
end;

function IsHexColor(S: String): Boolean;
var
  I: Integer;
begin
  Result := (Length(S) = 7) and (S[1] = '#');
  if Result then
    for I := 2 to 7 do
      if Pos(Uppercase(Copy(S, I, 1)), '0123456789ABCDEF') = 0 then Result := False;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID = ColorPage.ID) and ColorRadio[4].Checked and not IsHexColor(Trim(ColorEdit.Text)) then
  begin
    SuppressibleMsgBox(CustomMessage('BadColor'), mbError, MB_OK, IDOK);
    Result := False;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Lang, Theme, Color: String;
  Index, I: Integer;
begin
  if CurStep <> ssPostInstall then exit;
  Index := 0;
  for I := 0 to 2 do
    if LangRadio[I].Checked then Index := I;
  if LangRadio[3].Checked then Index := LangCombo.ItemIndex;
  case Index of
    0: Lang := 'ru';
    1: Lang := 'uk';
  else Lang := 'en';
  end;
  Theme := 'black';
  if ColorRadio[1].Checked then Theme := 'white';
  if ColorRadio[2].Checked then Theme := 'blue';
  if ColorRadio[3].Checked then Theme := 'lilac';
  if ColorRadio[4].Checked then Theme := 'custom';
  Color := '';
  if Theme = 'custom' then Color := Trim(ColorEdit.Text);
  SaveStringToFile(ExpandConstant('{app}\install-defaults.json'),
    '{"stamp":"' + GetDateTimeString('yyyymmddhhnnss', #0, #0) + '","language":"' + Lang +
    '","theme":"' + Theme + '","color":"' + Color + '"}', False);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if (CurUninstallStep = usPostUninstall) and not UninstallSilent then
    MsgBox(CustomMessage('DataKept'), mbInformation, MB_OK);
end;
