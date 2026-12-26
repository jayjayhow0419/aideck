using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AiDeck
{
    /// <summary>
    /// Interface languages. The Chinese text in the code is the key; one line per text: Chinese | English | 繁體 | 日本語 | 한국어.
    /// To add a language, add a column here and its name to Names.
    /// </summary>
    static class L
    {
        public static readonly string[][] Names = { new[] { "zh", "简体中文" }, new[] { "en", "English" }, new[] { "zht", "繁體中文" }, new[] { "ja", "日本語" }, new[] { "ko", "한국어" } };
        public static bool IsChinese => col == 0 || col == 2;
        static int col; static readonly Dictionary<string, string[]> map = new Dictionary<string, string[]>();

        public static void Use(string code)
        {
            if (string.IsNullOrEmpty(code))
            {
                var c = CultureInfo.CurrentUICulture; var n = c.Name.ToLowerInvariant(); var two = c.TwoLetterISOLanguageName;
                code = two == "zh" ? (n.Contains("tw") || n.Contains("hk") || n.Contains("mo") || n.Contains("hant") ? "zht" : "zh") : two == "ja" || two == "ko" ? two : "en";
            }
            col = Math.Max(0, Array.FindIndex(Names, x => x[0] == code));
        }
        public static string T(string s)
        {
            if (col == 0 || string.IsNullOrEmpty(s)) return s; string[] r;
            if (map.TryGetValue(s, out r)) return r[col];
            int i = s.IndexOf('：');                       // "打不开：" + what Windows said
            return i > 0 && map.TryGetValue(s.Substring(0, i + 1), out r) ? r[col] + s.Substring(i + 1) : s;
        }
        public static string F(string s, params object[] a) => string.Format(T(s), a);
        public static IEnumerable<string[]> Rows => map.Values;

        static L()
        {
            foreach (var line in Table.Split('\n')) { var p = line.Trim('\r').Split('|'); if (p.Length == Names.Length) map[p[0].Replace("\\n", "\n")] = p.Select(x => x.Replace("\\n", "\n")).ToArray(); }
        }
        const string Table = @"
保存失败：|Could not save: |儲存失敗：|保存できません：|저장 실패: 
填网址|Type address|填網址|URL を入力|주소 입력
这个窗口收不了，可能是以管理员身份运行的|This window can't be added. It may be running as administrator|這個視窗收不了，可能是以系統管理員身分執行的|このウィンドウは追加できません。管理者として実行中の可能性があります|이 창은 추가할 수 없습니다. 관리자 권한으로 실행 중일 수 있습니다
已收入「{0}」|Added ""{0}""|已收入「{0}」|「{0}」を追加しました|""{0}"" 추가됨
撤销|Undo|復原|元に戻す|실행 취소
「{0}」的另一个窗口已经关了，空格子已合并|The other ""{0}"" window was closed; its empty tile was removed|「{0}」的另一個視窗已經關了，空格子已合併|「{0}」のもう一つのウィンドウが閉じたため、空の枠を削除しました|""{0}""의 다른 창이 닫혀 빈 칸을 정리했습니다
放回「{0}」（登录还在）|Put back ""{0}"" (still signed in)|放回「{0}」（登入還在）|「{0}」を戻す（ログイン済み）|""{0}"" 다시 넣기 (로그인 유지됨)
新账号|New account|新帳號|新しいアカウント|새 계정
已加入 {0} 个独立账号，各登录一次即可|Added {0} separate accounts. Sign in to each once|已加入 {0} 個獨立帳號，各登入一次即可|{0} 個の独立したアカウントを追加しました。それぞれ一度ログインしてください|독립 계정 {0}개를 추가했습니다. 각각 한 번씩 로그인하세요
已收入「{0}」，登录一次即可|Added ""{0}"". Sign in once|已收入「{0}」，登入一次即可|「{0}」を追加しました。一度ログインしてください|""{0}"" 추가됨. 한 번만 로그인하세요
添加网页|Add web page|新增網頁|ウェブページを追加|웹페이지 추가
网址|Address|網址|URL|주소
名称|Name|名稱|名前|이름
账号数量|Accounts|帳號數量|アカウント数|계정 수
每个账号一个独立窗口，登录互不影响。第一次要各登录一次，以后自动登录。|Each account gets its own window and sign-in. Sign in once; it is remembered after that.|每個帳號一個獨立視窗，登入互不影響。第一次要各登入一次，以後自動登入。|アカウントごとに独立したウィンドウとログインです。最初に一度ログインすれば次回から自動です。|계정마다 별도의 창과 로그인을 사용합니다. 처음 한 번만 로그인하면 됩니다.
网址不对，例如 muse.ai|That is not a web address. Example: muse.ai|網址不對，例如 muse.ai|URL が正しくありません（例：muse.ai）|주소가 올바르지 않습니다. 예: muse.ai
添加|Add|新增|追加|추가
取消|Cancel|取消|キャンセル|취소
保存|Save|儲存|保存|저장
已释放到浏览器，以后不会自动打开|Opened in your browser. It won't open here again|已釋放到瀏覽器，以後不會自動開啟|ブラウザーで開きました。今後ここでは自動で開きません|브라우저로 내보냈습니다. 앞으로 자동으로 열리지 않습니다
已释放「{0}」，以后不会自动打开|Released ""{0}"". It won't open here again|已釋放「{0}」，以後不會自動開啟|「{0}」を外しました。今後は自動で開きません|""{0}""을(를) 내보냈습니다. 앞으로 자동으로 열리지 않습니다
删除「{0}」和它在本机保存的登录？\n\n网站上的账号和聊天不受影响，但这里要重新登录。这一步不能撤销。|Delete ""{0}"" and its sign-in on this computer?\n\nYour account and chats on the website are not affected, but you will have to sign in again here. This can't be undone.|刪除「{0}」和它在本機儲存的登入？\n\n網站上的帳號和聊天不受影響，但這裡要重新登入。這一步不能復原。|「{0}」とこの PC に保存されたログインを削除しますか？\n\nサイト上のアカウントとチャットには影響しませんが、ここでは再ログインが必要です。元に戻せません。|""{0}""와(과) 이 컴퓨터에 저장된 로그인을 삭제할까요?\n\n웹사이트의 계정과 대화에는 영향이 없지만 여기서는 다시 로그인해야 합니다. 되돌릴 수 없습니다.
网页还没打开，先点“重试”再删除|The page isn't open yet. Retry first, then delete|網頁還沒開啟，先點「重試」再刪除|ページがまだ開いていません。再試行してから削除してください|페이지가 아직 열리지 않았습니다. 다시 시도한 뒤 삭제하세요
删除登录失败：|Could not delete the sign-in: |刪除登入失敗：|ログインを削除できません：|로그인 삭제 실패: 
没读到网址：拖地址栏里的网址，或直接填|Couldn't read the address. Drag it from the address bar, or type it in|沒讀到網址：拖曳網址列裡的網址，或直接填寫|アドレスを読み取れませんでした。アドレスバーからドラッグするか、入力してください|주소를 읽지 못했습니다. 주소창에서 끌어오거나 직접 입력하세요
已隐藏，同一网站的窗口都生效|Hidden in every window of this site|已隱藏，同一網站的視窗都生效|非表示にしました（同じサイトの全ウィンドウに適用）|숨겼습니다. 같은 사이트의 모든 창에 적용됩니다
把 AI 拖进来|Drag your AI here|把 AI 拖進來|AI をここにドラッグ|AI를 여기로 끌어오세요
软件：拖它的标题栏　　网页：拖地址栏里的网址\n也可以点右上角的 ＋|Program: drag its title bar　　Web page: drag its address\nOr use ＋ at the top right|軟體：拖它的標題列　　網頁：拖網址列裡的網址\n也可以點右上角的 ＋|アプリ：タイトルバーをドラッグ　　ウェブ：URL をドラッグ\n右上の ＋ からも追加できます|프로그램: 제목 표시줄 끌기　　웹: 주소 끌기\n오른쪽 위 ＋ 로도 추가할 수 있습니다
登录后显示额度|Sign in to see limit|登入後顯示額度|ログインで残量表示|로그인하면 한도 표시
登录看额度|Sign in|登入看額度|ログイン|로그인
正在读额度…|Reading limit…|正在讀額度…|残量を確認中…|한도 확인 중…
额度读不到，点击重试|Limit unavailable, click to retry|額度讀不到，點擊重試|残量を取得できません。クリックで再試行|한도를 읽을 수 없음, 클릭하여 재시도
还是没读到「{0}」的额度。可以打开它的额度页看看|Still no limit for ""{0}"". You can open its usage page to check|還是沒讀到「{0}」的額度。可以打開它的額度頁看看|「{0}」の残量をまだ取得できません。使用量ページを開いて確認できます|""{0}""의 한도를 아직 읽지 못했습니다. 사용량 페이지를 열어 확인할 수 있습니다
打开额度页|Open usage page|打開額度頁|使用量ページを開く|사용량 페이지 열기
额度读不到|Unavailable|額度讀不到|取得不可|읽을 수 없음
点这里设置额度|Set up limit|點這裡設定額度|残量表示を設定|한도 설정하기
设置额度|Set up|設定額度|設定|설정
没有额度信息|No limit information|沒有額度資訊|残量情報なし|한도 정보 없음
带 AiDeck 走一遍：点这里，再打开网站里显示剩余额度的那一页，以后自动更新|Show AiDeck the way once: click here, then open the page of this site that shows what is left. It updates by itself after that|帶 AiDeck 走一遍：點這裡，再打開網站裡顯示剩餘額度的那一頁，以後自動更新|一度だけ場所を教えてください。ここをクリックし、残量が表示されるページを開くと、以後自動で更新します|한 번만 길을 알려 주세요. 여기를 클릭한 뒤 남은 한도가 보이는 페이지를 열면 이후 자동으로 갱신됩니다
先添加它的网页版，在网页版里设置一次额度页，这里就能用|Add its web version and set up the limit there once; it then works here too|先新增它的網頁版，在網頁版裡設定一次額度頁，這裡就能用|先にウェブ版を追加し、そこで残量ページを一度設定してください|먼저 웹 버전을 추가해 한도 페이지를 한 번 설정하면 여기서도 사용할 수 있습니다
请在「{0}」里点开能看到剩余额度的那一页，看到后点“就是这页”|In ""{0}"", open the page that shows what is left, then click ""This page""|請在「{0}」裡點開能看到剩餘額度的那一頁，看到後點「就是這頁」|「{0}」で残量が表示されるページを開き、「このページ」をクリックしてください|""{0}""에서 남은 한도가 보이는 페이지를 연 다음 ""이 페이지""를 클릭하세요
就是这页|This page|就是這頁|このページ|이 페이지
这一页没找到额度数字（要有百分比，或“已用 / 总量”）|No limit found on this page (it needs a percentage or ""used / total"")|這一頁沒找到額度數字（要有百分比，或「已用 / 總量」）|このページに残量が見つかりません（％ または「使用量 / 合計」が必要です）|이 페이지에서 한도를 찾지 못했습니다 (퍼센트 또는 ""사용 / 전체"" 필요)
再试一次|Try again|再試一次|もう一度|다시 시도
记住了，以后会自动更新额度|Got it. The limit now updates by itself|記住了，以後會自動更新額度|覚えました。以後自動で更新します|기억했습니다. 이제 한도가 자동으로 갱신됩니다
设置额度页…|Set up the limit page…|設定額度頁…|残量ページを設定…|한도 페이지 설정…
忘掉设置的额度页|Forget the limit page|忘掉設定的額度頁|残量ページの設定を削除|한도 페이지 설정 지우기
额度更新间隔|Update limits|額度更新間隔|残量の更新間隔|한도 갱신 간격
每 {0} 分钟|Every {0} minutes|每 {0} 分鐘|{0} 分ごと|{0}분마다
只在点击时更新|Only when clicked|只在點擊時更新|クリック時のみ|클릭할 때만
点击更新|Click to refresh|點擊更新|クリックで更新|클릭하여 새로고침
软件自己的额度读不到。点一下，在 {0} 官网登录同一个账号，以后自动显示|A program's own limit can't be read. Click and sign in to the same account on the {0} website; it shows automatically after that|軟體自己的額度讀不到。點一下，在 {0} 官網登入同一個帳號，以後自動顯示|アプリ自体の残量は読めません。クリックして {0} の公式サイトで同じアカウントにログインすると、以後自動で表示します|프로그램의 한도는 직접 읽을 수 없습니다. 클릭해 {0} 공식 사이트에서 같은 계정으로 로그인하면 이후 자동으로 표시됩니다
正在读取|Reading|正在讀取|読み取り中|읽는 중
没读到。可能没登录，或网站改版了。点击重试|Nothing found. You may be signed out, or the site changed. Click to retry|沒讀到。可能沒登入，或網站改版了。點擊重試|取得できませんでした。未ログインか、サイトが変更された可能性があります。クリックで再試行|읽지 못했습니다. 로그아웃 상태이거나 사이트가 바뀌었을 수 있습니다. 클릭하여 재시도
拖动换位置，拖到窗口外就移出，双击放大|Drag to move, drag outside to remove, double-click to enlarge|拖動換位置，拖到視窗外就移出，按兩下放大|ドラッグで移動、外へドラッグで取り外し、ダブルクリックで拡大|끌어서 이동, 창 밖으로 끌면 내보내기, 두 번 클릭하면 확대
菜单|Menu|選單|メニュー|메뉴
放大|Enlarge|放大|拡大|확대
缩回|Shrink back|縮回|元のサイズ|원래 크기로
松开：移出 AiDeck，在浏览器里打开|Release to open it in your browser|放開：移出 AiDeck，在瀏覽器裡開啟|離すとブラウザーで開きます|놓으면 브라우저에서 열립니다
松开：把「{0}」放回桌面|Release to put ""{0}"" back on the desktop|放開：把「{0}」放回桌面|離すと「{0}」をデスクトップに戻します|놓으면 ""{0}""을(를) 바탕화면으로 되돌립니다
释放（以后不再自动打开）|Release (won't open again)|釋放（以後不再自動開啟）|取り外す（今後自動で開かない）|내보내기 (다시 자동으로 열지 않음)
改名…|Rename…|重新命名…|名前を変更…|이름 바꾸기…
改名|Rename|重新命名|名前を変更|이름 바꾸기
移到分类|Move to category|移到分類|カテゴリに移動|분류로 이동
登录后显示额度…|Sign in to see the limit…|登入後顯示額度…|ログインして残量を表示…|로그인하고 한도 보기…
更新额度|Refresh limit|更新額度|残量を更新|한도 새로고침
换额度账号…|Use another account for the limit…|換額度帳號…|残量用アカウントを変更…|한도용 계정 바꾸기…
刷新|Reload|重新整理|再読み込み|새로고침
回到首页|Home page|回到首頁|ホームへ|홈으로
隐藏多余部分…|Hide parts of the page…|隱藏多餘部分…|不要な部分を隠す…|불필요한 부분 숨기기…
恢复隐藏的 {0} 处|Show {0} hidden parts|恢復隱藏的 {0} 處|隠した {0} か所を表示|숨긴 {0}곳 다시 표시
文字大小|Text size|文字大小|文字サイズ|글자 크기
自动|Automatic|自動|自動|자동
登录已删除|Sign-in deleted|登入已刪除|ログイン情報を削除しました|로그인을 삭제했습니다
登录不了？改用浏览器窗口|Can't sign in? Use a browser window|登入不了？改用瀏覽器視窗|ログインできない場合はブラウザーを使う|로그인이 안 되나요? 브라우저 창 사용
删除账号窗口和登录…|Delete this account and its sign-in…|刪除帳號視窗和登入…|このアカウントとログインを削除…|이 계정과 로그인 삭제…
启动命令…|Start command…|啟動命令…|起動コマンド…|시작 명령…
启动命令|Start command|啟動命令|起動コマンド|시작 명령
画面不对？重新显示|Looks wrong? Draw it again|畫面不對？重新顯示|表示がおかしい場合は再描画|화면이 이상한가요? 다시 그리기
保留它的标题栏|Keep its title bar|保留它的標題列|タイトルバーを残す|제목 표시줄 유지
名称不能空|Enter a name|名稱不能空|名前を入力してください|이름을 입력하세요
程序|Program|程式|プログラム|프로그램
（商店应用，自动识别）|(Store app, found automatically)|（市集應用程式，自動識別）|（ストアアプリ・自動認識）|(스토어 앱, 자동 인식)
参数|Arguments|參數|引数|인수
文件夹|Folder|資料夾|フォルダー|폴더
下次打开时按这里启动。|Used the next time it is started.|下次開啟時按這裡啟動。|次回の起動から使われます。|다음 실행부터 적용됩니다.
程序不能空|Enter a program|程式不能空|プログラムを入力してください|프로그램을 입력하세요
网址…|Web address…|網址…|URL…|주소…
网页 AI|Web AI|網頁 AI|ウェブ AI|웹 AI
桌面软件|Desktop apps|桌面軟體|デスクトップ|데스크톱 앱
其他|Other|其他|その他|기타
文件夹|Folder|資料夾|フォルダー|폴더
文件夹…|Folder…|資料夾…|フォルダー…|폴더…
选一个文件夹放进来|Choose a folder to add|選一個資料夾放進來|追加するフォルダーを選択|추가할 폴더를 선택하세요
找不到这个文件夹，可能已删除或搬走|This folder can't be found. It may have been deleted or moved|找不到這個資料夾，可能已刪除或搬走|フォルダーが見つかりません。削除または移動された可能性があります|폴더를 찾을 수 없습니다. 삭제되었거나 이동했을 수 있습니다
新消息提醒|New message alerts|新訊息提醒|新着メッセージの通知|새 메시지 알림
每分钟叫醒网页（试用）|Wake pages every minute (trial)|每分鐘喚醒網頁（試用）|毎分ページを起こす（試用）|매분 페이지 깨우기 (시험용)
清空|Clear|清空|すべて削除|비우기
图片|Picture|圖片|画像|이미지
文件中转条|File shelf|檔案中轉條|ファイル一時置き場|파일 보관함
正在放进来…|Adding…|正在放進來…|追加中…|추가하는 중…
按住拖进聊天框；按 Ctrl 点可以多选；双击打开所在文件夹|Drag into a chat; Ctrl+click selects several; double-click opens the folder|按住拖進聊天框；按 Ctrl 點可以多選；按兩下開啟所在資料夾|チャットへドラッグ。Ctrl+クリックで複数選択、ダブルクリックでフォルダーを開く|채팅으로 끌기, Ctrl+클릭으로 여러 개 선택, 두 번 클릭하면 폴더 열기
删除（放进回收站）|Delete (to the Recycle Bin)|刪除（放進資源回收筒）|削除（ごみ箱へ）|삭제 (휴지통으로)
清空全部（放进回收站）|Clear all (to the Recycle Bin)|清空全部（放進資源回收筒）|すべて削除（ごみ箱へ）|모두 비우기 (휴지통으로)
已清空 {0} 个文件，在回收站里还能找回|Cleared {0} files. They are in the Recycle Bin|已清空 {0} 個檔案，在資源回收筒裡還能找回|{0} 個のファイルを削除しました。ごみ箱から戻せます|파일 {0}개를 비웠습니다. 휴지통에서 되돌릴 수 있습니다
有文件正在使用，没删掉|Some files are in use and were not deleted|有檔案正在使用，沒刪掉|使用中のファイルは削除できませんでした|사용 중인 파일은 삭제하지 못했습니다
中转文件夹用不了：{0}|The shelf folder can't be used: {0}|中轉資料夾用不了：{0}|一時置き場のフォルダーを使えません：{0}|보관함 폴더를 사용할 수 없습니다: {0}
没放进来：{0}|Not added: {0}|沒放進來：{0}|追加できませんでした：{0}|추가하지 못했습니다: {0}
保存失败：{0}|Could not save: {0}|儲存失敗：{0}|保存できませんでした：{0}|저장하지 못했습니다: {0}
还有文件没下载完，等一下再换|Files are still downloading. Try again in a moment|還有檔案沒下載完，等一下再換|ダウンロード中です。終わってから変更してください|다운로드가 끝난 뒤 다시 시도하세요
以后放在 {0}|Files are now kept in {0}|以後放在 {0}|今後は {0} に置きます|이제 {0}에 보관합니다
以后放在 {0}。有文件没搬过来，还在原来的文件夹|Files are now kept in {0}. Some could not be moved and are still in the old folder|以後放在 {0}。有檔案沒搬過來，還在原來的資料夾|今後は {0} に置きます。移動できなかったファイルは元のフォルダーにあります|이제 {0}에 보관합니다. 옮기지 못한 파일은 이전 폴더에 있습니다
这张图片取不出来，可以先在网页里下载|This picture can't be taken from the page. Download it there first|這張圖片取不出來，可以先在網頁裡下載|この画像は取り出せません。先にページでダウンロードしてください|이 이미지를 가져올 수 없습니다. 먼저 페이지에서 다운로드하세요
这个网页没接住，图片放在下面的中转条里了|This page didn't take it. The picture is on the shelf below|這個網頁沒接住，圖片放在下面的中轉條裡了|このページは受け取れませんでした。画像は下の一時置き場にあります|이 페이지가 받지 못했습니다. 이미지는 아래 보관함에 있습니다
「{0}」没下载成功|""{0}"" was not downloaded|「{0}」沒下載成功|「{0}」をダウンロードできませんでした|""{0}""을(를) 다운로드하지 못했습니다
打开所在文件夹|Open its folder|開啟所在資料夾|フォルダーを開く|폴더 열기
另存到…|Save a copy…|另存到…|コピーを保存…|사본 저장…
打开中转文件夹|Open the shelf folder|開啟中轉資料夾|一時置き場を開く|보관함 폴더 열기
存放位置|Location|存放位置|保存場所|위치
现在：{0}|Now: {0}|現在：{0}|現在：{0}|현재: {0}
{0} 盘|Drive {0}|{0} 碟|{0} ドライブ|{0} 드라이브
选文件夹…|Choose a folder…|選資料夾…|フォルダーを選択…|폴더 선택…
中转文件放在哪里|Where to keep the files|中轉檔案放在哪裡|ファイルの保存場所|파일을 보관할 위치
下载的文件放进中转条|Put downloads on the shelf|下載的檔案放進中轉條|ダウンロードを一時置き場に入れる|다운로드를 보관함에 넣기
下载的文件放在这里，按住拖进聊天框就能发|Downloads land here. Drag one into a chat to send it|下載的檔案放在這裡，按住拖進聊天框就能發|ダウンロードしたファイルをチャットへドラッグ|다운로드한 파일을 채팅으로 끌어 보내세요
还没有文件。在网页里点下载，或把文件拖到这里|No files yet. Download in a page or drop files here|還沒有檔案。在網頁裡點下載，或把檔案拖到這裡|まだありません。ページでダウンロードするか、ここにドロップ|아직 파일이 없습니다. 페이지에서 다운로드하거나 여기에 놓으세요
分类和布局|Groups and layout|分類和佈局|グループとレイアウト|그룹과 레이아웃
消息|Messages|訊息|メッセージ|메시지
打开目录|Open folder|打開目錄|フォルダーを開く|폴더 열기
当前|Latest|目前|最新|최신
上一个|Previous|上一個|1つ前|이전
更早 {0} 个|{0} older|更早 {0} 個|以前の {0} 件|이전 {0}개
收起|Show less|收起|閉じる|접기
显示中转条|Show the shelf|顯示中轉條|一時置き場を表示|보관함 표시
打开中转条|Open the shelf|打開中轉條|一時置き場を開く|보관함 열기
关闭中转条|Close the shelf|關閉中轉條|一時置き場を閉じる|보관함 닫기
「{0}」在中转条里|""{0}"" is on the shelf|「{0}」在中轉條裡|「{0}」は一時置き場にあります|""{0}""이(가) 보관함에 있습니다
更新说明|What's new|更新說明|更新内容|업데이트 안내
AiDeck 已更新到 {0}|AiDeck was updated to {0}|AiDeck 已更新到 {0}|AiDeck を {0} に更新しました|AiDeck이(가) {0}(으)로 업데이트되었습니다
多了什么，怎么用：|What is new and how to use it:|多了什麼，怎麼用：|新機能と使い方：|새로운 기능과 사용 방법:
知道了|Got it|知道了|OK|확인
完整更新日志|Full changelog|完整更新日誌|すべての更新履歴|전체 업데이트 기록
想再看，点右上角 ☰ → 更新说明。|To see it again: ☰ → What's new.|想再看，點右上角 ☰ → 更新說明。|もう一度見るには ☰ → 更新内容。|다시 보려면 ☰ → 업데이트 안내.
正在用的那一格会亮起来|The window in use lights up|正在用的那一格會亮起來|使用中のウィンドウが光ります|사용 중인 창이 강조됩니다
标题变色、亮起边框，一眼知道字会打到哪里。|Its title and border are highlighted, so you know where your typing goes.|標題變色、亮起邊框，一眼知道字會打到哪裡。|タイトルと枠の色が変わり、入力先がひと目で分かります。|제목과 테두리 색이 바뀌어 입력할 창을 바로 알 수 있습니다.
不用设置，点一下哪一格，哪一格就亮。|Nothing to set up. Click a window and it lights up.|不用設定，點一下哪一格，哪一格就亮。|設定は不要です。クリックしたウィンドウが光ります。|설정할 필요 없이 클릭한 창이 강조됩니다.
网页里下载的文件，会出现在窗口最下面。|Files you download in a page appear at the bottom of the window.|網頁裡下載的檔案，會出現在視窗最下面。|ページでダウンロードしたファイルが、ウィンドウの一番下に表示されます。|페이지에서 다운로드한 파일이 창 맨 아래에 나타납니다.
1. 在网页里点下载\n2. 按住中转条里的文件，拖进任何一格的聊天框\n3. × 删除一个，“清空”删除全部，都在回收站里\n关闭点它最右边的箭头，再打开点右上角的中转条按钮。换存放的盘：⋯ → 存放位置。|1. Click download in a page\n2. Drag the file from the shelf into any chat\n3. × deletes one, Clear deletes all; both go to the Recycle Bin\nClose the shelf with the arrow at its right end and open it with the shelf button at the top right. To use another drive: ⋯ → Location.|1. 在網頁裡點下載\n2. 按住中轉條裡的檔案，拖進任何一格的聊天框\n3. × 刪除一個，「清空」刪除全部，都在資源回收筒裡\n關閉點它最右邊的箭頭，再打開點右上角的中轉條按鈕。換存放的碟：⋯ → 存放位置。|1. ページでダウンロードをクリック\n2. ファイルを好きなチャットへドラッグ\n3. × で1件、「すべて削除」で全件をごみ箱へ\n右端の矢印で閉じ、右上のボタンで開きます。保存先の変更：⋯ → 保存場所。|1. 페이지에서 다운로드 클릭\n2. 보관함의 파일을 원하는 채팅으로 끌기\n3. ×는 하나, ""비우기""는 모두 휴지통으로 이동\n오른쪽 끝 화살표로 닫고 오른쪽 위 버튼으로 엽니다. 드라이브 변경: ⋯ → 위치.
图片直接拖给另一个 AI|Drag pictures to another AI|圖片直接拖給另一個 AI|画像を別の AI へドラッグ|이미지를 다른 AI로 끌기
不用先存到电脑里。|No need to save them first.|不用先存到電腦裡。|保存する必要はありません。|먼저 저장할 필요가 없습니다.
按住一个网页里的图片，拖到另一个网页的聊天框里松手。|Hold a picture in one page and drop it on the chat box of another.|按住一個網頁裡的圖片，拖到另一個網頁的聊天框裡放開。|ページの画像をつかみ、別のページのチャット欄で離します。|페이지의 이미지를 잡아 다른 페이지의 채팅 상자에 놓으세요.
没在看的 AI 网页来了消息，格子上出现红点，分类上的红色数字是有几格。|A red dot marks a page with a new message; the red number on a group counts such windows.|沒在看的 AI 網頁來了訊息，格子上出現紅點，分類上的紅色數字是有幾格。|見ていないページに新着があると赤い点が付きます。グループの赤い数字はその数です。|보고 있지 않은 페이지에 새 메시지가 오면 빨간 점이 나타납니다. 그룹의 빨간 숫자는 그런 창의 수입니다.
鼠标移到那一格，红点就消失。不想要：☰ → 消息 → 新消息提醒。|Move the mouse over the window to clear it. To turn it off: ☰ → Messages → New message alerts.|滑鼠移到那一格，紅點就消失。不想要：☰ → 訊息 → 新訊息提醒。|マウスを重ねると消えます。オフにするには ☰ → メッセージ → 新着メッセージの通知。|마우스를 올리면 사라집니다. 끄려면 ☰ → 메시지 → 새 메시지 알림.
可以放文件夹了|Folders too|可以放資料夾了|フォルダーも置けます|폴더도 넣을 수 있습니다
多了“其他”分类，放文件夹和不是 AI 的软件。|A new ""Other"" group holds folders and programs that are not AI.|多了「其他」分類，放資料夾和不是 AI 的軟體。|「その他」グループに、フォルダーや AI 以外のアプリを置けます。|""기타"" 그룹에 폴더와 AI가 아닌 프로그램을 넣을 수 있습니다.
把文件夹直接拖进来，或点 ＋ → 文件夹。里面的文件可以拖进聊天框。|Drag a folder in, or click ＋ → Folder. Files in it can be dragged into a chat.|把資料夾直接拖進來，或點 ＋ → 資料夾。裡面的檔案可以拖進聊天框。|フォルダーをドラッグするか ＋ → フォルダー。中のファイルはチャットへドラッグできます。|폴더를 끌어다 놓거나 ＋ → 폴더를 클릭하세요. 안의 파일은 채팅으로 끌 수 있습니다.
额度更准|Better limits|額度更準|残量がより正確に|더 정확한 한도
Claude 显示下次重置时间；Antigravity 的 Gemini 和 Claude/GPT 分开显示。|Claude shows its next reset; Antigravity shows Gemini and Claude/GPT apart.|Claude 顯示下次重置時間；Antigravity 的 Gemini 和 Claude/GPT 分開顯示。|Claude は次のリセット時刻を表示し、Antigravity は Gemini と Claude/GPT を分けて表示します。|Claude는 다음 초기화 시간을 표시하고, Antigravity는 Gemini와 Claude/GPT를 나누어 표시합니다.
软件的额度要登录一次才有。登错了账号：点那一格的 ⋯ → 换额度账号。|A desktop app needs one sign-in for its limit. Wrong account? Use ⋯ on its window and change the account.|軟體的額度要登入一次才有。登錯了帳號：點那一格的 ⋯ → 換額度帳號。|デスクトップアプリの残量には一度ログインが必要です。アカウントの変更はそのウィンドウの ⋯ から。|데스크톱 앱의 한도를 보려면 한 번 로그인해야 합니다. 계정 변경은 해당 창의 ⋯에서 할 수 있습니다.
新|New|新|新着|새 기능
断线后自动补上|Catches up by itself|斷線後自動補上|切断後に自動で追いつく|연결이 끊긴 뒤 자동으로 따라잡기
电脑睡醒或断网恢复后，网页会自己刷新，把漏掉的消息补上。|After sleep or a lost connection, pages reload by themselves and fetch what they missed.|電腦睡醒或斷網恢復後，網頁會自己重新整理，把漏掉的訊息補上。|スリープや切断から戻ると、ページが自動で再読み込みし、見逃した分を取得します。|절전이나 연결 끊김에서 돌아오면 페이지가 스스로 새로 고쳐 놓친 메시지를 가져옵니다.
不用操作。等你一分钟没动那一格、没有打了一半的字，才会刷新。还是觉得慢：☰ → 消息 → 每分钟叫醒网页（试用）。|Nothing to do. It waits until you have not used the window for a minute and no text is half typed. Still slow? ☰ → Messages → Wake pages every minute (trial).|不用操作。等你一分鐘沒動那一格、沒有打了一半的字，才會重新整理。還是覺得慢：☰ → 訊息 → 每分鐘喚醒網頁（試用）。|操作は不要です。1分間使っておらず、入力途中の文字がないときだけ再読み込みします。まだ遅い場合は ☰ → メッセージ → 毎分ページを起こす（試用）。|할 일은 없습니다. 1분 동안 쓰지 않았고 입력 중인 글이 없을 때만 새로 고칩니다. 그래도 느리면 ☰ → 메시지 → 매분 페이지 깨우기 (시험용).
彩色额度条|Coloured limit bars|彩色額度條|色分けされた残量バー|색으로 보는 한도
每一格顶部显示还剩多少：绿色充足，橙色剩 40% 以下，红色剩 15% 以下。|The top of each window shows what is left: green is plenty, amber is 40% or less, red is 15% or less.|每一格頂部顯示還剩多少：綠色充足，橙色剩 40% 以下，紅色剩 15% 以下。|各ウィンドウの上部に残量を表示します。緑は十分、橙は40%以下、赤は15%以下です。|각 창 위에 남은 양을 표시합니다. 초록은 충분, 주황은 40% 이하, 빨강은 15% 이하입니다.
鼠标放上去看全部和重置时间；点一下马上更新。多久更新一次：☰ → 额度更新间隔。|Hover to see all limits and reset times; click to refresh. How often: see the interval in ☰.|滑鼠放上去看全部和重置時間；點一下馬上更新。多久更新一次：☰ → 額度更新間隔。|マウスを重ねるとすべての残量とリセット時刻を表示、クリックで更新します。更新間隔は ☰ で変更できます。|마우스를 올리면 모든 한도와 초기화 시간이 보이고, 클릭하면 새로 고칩니다. 간격은 ☰에서 바꿀 수 있습니다.
在软件里更新|Update inside the app|在軟體裡更新|アプリ内で更新|앱에서 바로 업데이트
有新版本会提示，布局和登录都保留。|AiDeck tells you about new versions. Your layout and logins stay.|有新版本會提示，佈局和登入都保留。|新しいバージョンをお知らせします。配置とログインはそのままです。|새 버전을 알려 줍니다. 배치와 로그인은 그대로 유지됩니다.
☰ → 检查更新 → 现在更新，会自动下载、安装、重新打开。|☰ → Check for updates → Update now. It downloads, installs and opens again by itself.|☰ → 檢查更新 → 現在更新，會自動下載、安裝、重新打開。|☰ → 更新を確認 → 今すぐ更新。ダウンロード、インストール、再起動まで自動です。|☰ → 업데이트 확인 → 지금 업데이트. 다운로드, 설치, 다시 열기까지 자동입니다.
其他小改进|Smaller improvements|其他小改進|その他の改善|그 밖의 개선
窗口大小和位置拖完马上保存；切到别的分类，网页也照常收消息；桌面软件拖出去再放回来，不用重新登录额度。|Window size and position are saved right away; pages keep receiving messages while another group is shown; a desktop app dragged out and back keeps its quota sign-in.|視窗大小和位置拖完馬上儲存；切到別的分類，網頁也照常收訊息；桌面軟體拖出去再放回來，不用重新登入額度。|ウィンドウの大きさと位置をすぐに保存。別のグループを表示中もページは受信を続けます。デスクトップアプリを出し入れしても残量のログインは保たれます。|창 크기와 위치를 바로 저장합니다. 다른 그룹을 보는 동안에도 페이지가 메시지를 계속 받습니다. 데스크톱 앱을 꺼냈다 다시 넣어도 한도 로그인이 유지됩니다.
都是自动的，不用设置。|All automatic, nothing to set up.|都是自動的，不用設定。|すべて自動で、設定は不要です。|모두 자동이며 설정할 필요가 없습니다.
每次更新后自动出现一次，写明最近几版的全部功能和用法，新的标着“新”。|Shown once after every update, with everything from the recent versions and how to use it. New things are marked.|每次更新後自動出現一次，寫明最近幾版的全部功能和用法，新的標著「新」。|更新のたびに一度表示し、最近のバージョンの全機能と使い方を載せます。新しいものには印が付きます。|업데이트할 때마다 한 번 나타나 최근 버전의 모든 기능과 사용 방법을 보여 줍니다. 새로운 것은 표시됩니다.
放回下载文件夹|Back to Downloads|放回下載資料夾|ダウンロードに戻す|다운로드 폴더로 되돌리기
桌面软件下载的文件也进中转条|Downloads of desktop apps too|桌面軟體下載的檔案也進中轉條|デスクトップアプリのダウンロードも|데스크톱 앱의 다운로드도
Claude 这类桌面软件放在 AiDeck 里用时，点下载，文件会自动进中转条。|When you download in a desktop app such as Claude inside AiDeck, the file goes to the shelf by itself.|Claude 這類桌面軟體放在 AiDeck 裡用時，點下載，檔案會自動進中轉條。|AiDeck の中で Claude などのデスクトップアプリからダウンロードすると、ファイルは自動で一時置き場に入ります。|AiDeck 안에서 Claude 같은 데스크톱 앱으로 다운로드하면 파일이 자동으로 보관함에 들어갑니다.
不用设置。文件会先出现在“下载”文件夹，下完一两秒后挪过来。把软件拖出 AiDeck，就照它自己的方式存。不想要：中转条的 ⋯ → 下载的文件放进中转条。|Nothing to set up. The file first lands in Downloads and moves over a second or two after it is complete. An app dragged out of AiDeck saves in its own way. To turn it off: ⋯ on the shelf → Put downloads on the shelf.|不用設定。檔案會先出現在「下載」資料夾，下完一兩秒後挪過來。把軟體拖出 AiDeck，就照它自己的方式存。不想要：中轉條的 ⋯ → 下載的檔案放進中轉條。|設定は不要です。まず「ダウンロード」に保存され、完了の1〜2秒後に移動します。AiDeck の外に出したアプリは、そのアプリの方法で保存します。オフにするには一時置き場の ⋯ から。|설정할 필요가 없습니다. 먼저 다운로드 폴더에 저장되고 완료 1~2초 뒤에 옮겨집니다. AiDeck 밖으로 꺼낸 앱은 원래 방식대로 저장합니다. 끄려면 보관함의 ⋯에서 바꾸세요.
正在移动「{0}」|Moving ""{0}""|正在移動「{0}」|「{0}」を移動中|""{0}"" 이동 중
松手，和「{0}」互换位置|Drop to swap with ""{0}""|放開，和「{0}」互換位置|離すと「{0}」と入れ替わります|놓으면 ""{0}""와(과) 자리를 바꿉니다
颜色|Colour|顏色|色|색
蓝|Blue|藍|青|파랑
橙|Orange|橙|オレンジ|주황
绿|Green|綠|緑|초록
紫|Purple|紫|紫|보라
粉|Pink|粉|ピンク|분홍
青|Teal|青|青緑|청록
棕|Brown|棕|茶|갈색
湖蓝|Lake blue|湖藍|水色|하늘색
金|Gold|金|金|금색
灰|Grey|灰|グレー|회색
每一格一个颜色，名字更大|A colour for each window, larger names|每一格一個顏色，名字更大|ウィンドウごとの色と大きな名前|창마다 다른 색과 큰 이름
同一个 AI 开了好几个，也能一眼分清哪个是哪个。正在用的那一格是实色。|Several windows of the same AI are easy to tell apart. The one in use has a solid colour.|同一個 AI 開了好幾個，也能一眼分清哪個是哪個。正在用的那一格是實色。|同じ AI をいくつ開いても、ひと目で見分けられます。使用中のウィンドウは濃い色になります。|같은 AI를 여러 개 열어도 한눈에 구분됩니다. 사용 중인 창은 진한 색입니다.
颜色自动分好。想换：点那一格的 ⋯ → 颜色；改名字：⋯ → 改名。换位置：按住标题，拖到另一格上松手，两格就互换。|Colours are given by themselves. To change: ⋯ on the window → Colour; to rename: ⋯ → Rename. To move: drag a title onto another window and drop it to swap the two.|顏色自動分好。想換：點那一格的 ⋯ → 顏色；改名字：⋯ → 改名。換位置：按住標題，拖到另一格上放開，兩格就互換。|色は自動で決まります。変更は ⋯ → 色、名前は ⋯ から。移動はタイトルを別のウィンドウの上へドラッグして離すと入れ替わります。|색은 자동으로 정해집니다. 바꾸려면 ⋯ → 색, 이름도 ⋯에서 바꿉니다. 자리를 바꾸려면 제목을 다른 창 위로 끌어 놓으세요.
额度始终显示完整|Allowances are always shown in full|額度始終顯示完整|残量はいつも全部表示|한도는 항상 전부 표시
额度的字随格子宽窄变大变小，不会被截断。|The figures grow and shrink with the window and are never cut off.|額度的字隨格子寬窄變大變小，不會被截斷。|文字の大きさはウィンドウの幅に合わせて変わり、途中で切れません。|글자 크기가 창 너비에 맞춰 바뀌며 잘리지 않습니다.
不用设置。格子窄的时候，额度单独占名字下面一行；点额度可以马上重新读取。|Nothing to set up. In a narrow window they have a row of their own below the name; click them to read them again.|不用設定。格子窄的時候，額度單獨占名字下面一行；點額度可以馬上重新讀取。|設定は不要です。幅が狭いときは名前の下の行に表示されます。クリックすると読み直します。|설정할 것은 없습니다. 창이 좁으면 이름 아래 줄에 따로 표시됩니다. 누르면 다시 읽습니다.
点击改名，按住可以拖动|Click to rename, hold to drag|點擊改名，按住可以拖動|クリックで名前を変更、押したままドラッグで移動|클릭하면 이름 변경, 누른 채 끌면 이동
点名字直接改|Click a name to change it|點名字直接改|名前をクリックして変更|이름을 눌러 바로 변경
不用再打开菜单。|No menu needed.|不用再打開選單。|メニューを開く必要はありません。|메뉴를 열 필요가 없습니다.
点一下格子顶部的名字，直接打字；点其他地方或按回车就自动保存，按 Esc 放弃。|Click the name at the top of a window and type. A click anywhere else, or Enter, saves it; Esc cancels.|點一下格子頂部的名字，直接打字；點其他地方或按 Enter 就自動儲存，按 Esc 放棄。|ウィンドウ上部の名前をクリックして入力します。ほかの場所をクリックするか Enter で保存、Esc で取り消します。|창 위쪽의 이름을 누르고 입력하세요. 다른 곳을 누르거나 Enter를 누르면 저장되고, Esc는 취소입니다.
编程|Coding|程式開發|開発|코딩
全部|All|全部|すべて|전체
电脑上的 AI 软件（正在查找…）|AI apps on this PC (searching…)|電腦上的 AI 軟體（正在尋找…）|この PC の AI アプリ（検索中…）|이 PC의 AI 앱 (찾는 중…)
电脑上的 AI 软件|AI apps on this PC|電腦上的 AI 軟體|この PC の AI アプリ|이 PC의 AI 앱
正在运行的软件|Running programs|正在執行的軟體|実行中のプログラム|실행 중인 프로그램
放回释放过的账号|Put back a released account|放回釋放過的帳號|外したアカウントを戻す|내보낸 계정 다시 넣기
全屏　F11|Full screen　F11|全螢幕　F11|全画面　F11|전체 화면　F11
开机自动打开|Open when Windows starts|開機自動開啟|Windows 起動時に開く|Windows 시작 시 열기
外观|Appearance|外觀|外観|화면 모드
跟随系统|Follow Windows|跟隨系統|システムに合わせる|시스템 설정 따르기
白天|Light|白天|ライト|라이트
黑夜|Dark|黑夜|ダーク|다크
语言|Language|語言|言語|언어
新建分类…|New category…|新增分類…|新しいカテゴリ…|새 분류…
新建分类|New category|新增分類|新しいカテゴリ|새 분류
分类改名|Rename category|分類重新命名|カテゴリ名を変更|분류 이름 바꾸기
删除分类|Delete category|刪除分類|カテゴリを削除|분류 삭제
恢复默认布局|Reset layout|恢復預設版面|レイアウトを初期化|기본 배치로 되돌리기
打开数据文件夹（含登录，勿分享）|Open data folder (has sign-ins, don't share)|開啟資料夾（含登入，勿分享）|データフォルダーを開く（ログイン情報あり・共有禁止）|데이터 폴더 열기 (로그인 포함, 공유 금지)
一键优化布局|Arrange windows automatically|一鍵最佳化版面|レイアウトを自動調整|배치 자동 정리
已按 {0} 个窗口重新排好|Rearranged {0} windows|已按 {0} 個視窗重新排好|{0} 個のウィンドウを並べ直しました|창 {0}개를 다시 배치했습니다
添加|Add|新增|追加|추가
缺少 Microsoft Edge WebView2|Microsoft Edge WebView2 is missing|缺少 Microsoft Edge WebView2|Microsoft Edge WebView2 がありません|Microsoft Edge WebView2가 없습니다
去下载|Download|去下載|ダウンロード|다운로드
网页打不开：|The page can't be opened: |網頁打不開：|ページを開けません：|페이지를 열 수 없음: 
重试|Retry|重試|再試行|다시 시도
网页组件意外退出|The web component stopped|網頁元件意外結束|ウェブ コンポーネントが停止しました|웹 구성 요소가 중지됨
重新打开|Open again|重新開啟|開き直す|다시 열기
这个网页崩溃了|This page crashed|這個網頁當掉了|ページがクラッシュしました|페이지가 비정상 종료됨
重新加载|Reload|重新載入|再読み込み|새로고침
装好后点重试|Install it, then retry|裝好後點重試|インストール後に再試行|설치 후 다시 시도
找不到这个软件，可能已卸载或搬走|This program was not found. It may have been removed|找不到這個軟體，可能已移除或搬走|プログラムが見つかりません。削除された可能性があります|프로그램을 찾을 수 없습니다. 삭제되었을 수 있습니다
正在打开…|Opening…|正在開啟…|開いています…|여는 중…
打不开：|Can't open: |打不開：|開けません：|열 수 없음: 
已关闭|Closed|已關閉|閉じています|닫힘
打开|Open|開啟|開く|열기
没等到它的窗口。你也可以把窗口直接拖进来|Its window did not appear. You can also drag the window in|沒等到它的視窗。你也可以把視窗直接拖進來|ウィンドウが表示されません。直接ドラッグして追加もできます|창이 나타나지 않았습니다. 창을 직접 끌어와도 됩니다
正在切换窗口…|Switching windows…|正在切換視窗…|ウィンドウを切り替え中…|창 전환 중…
已最小化|Minimized|已最小化|最小化中|최소화됨
恢复|Restore|還原|元に戻す|복원
在后台运行|Running in the background|在背景執行|バックグラウンドで実行中|백그라운드에서 실행 중
Windows 不让移动它，可能是以管理员身份运行的|Windows won't let it be moved. It may be running as administrator|Windows 不讓移動它，可能是以系統管理員身分執行的|移動できません。管理者として実行中の可能性があります|이동할 수 없습니다. 관리자 권한으로 실행 중일 수 있습니다
{0}：登录后关掉这个窗口，就会显示额度|{0}: sign in, then close this window to see the limit|{0}：登入後關掉這個視窗，就會顯示額度|{0}：ログイン後にこのウィンドウを閉じると残量が表示されます|{0}: 로그인한 뒤 이 창을 닫으면 한도가 표시됩니다
每周|Weekly|每週|週間|주간
每月|Monthly|每月|月間|월간
每日|Daily|每日|1 日|일간
5 小时|5 hours|5 小時|5 時間|5시간
额度|Limit|額度|上限|한도
今天 {0}|today {0}|今天 {0}|今日 {0}|오늘 {0}
明天 {0}|tomorrow {0}|明天 {0}|明日 {0}|내일 {0}
周日 {0}|Sun {0}|週日 {0}|日曜 {0}|일 {0}
周一 {0}|Mon {0}|週一 {0}|月曜 {0}|월 {0}
周二 {0}|Tue {0}|週二 {0}|火曜 {0}|화 {0}
周三 {0}|Wed {0}|週三 {0}|水曜 {0}|수 {0}
周四 {0}|Thu {0}|週四 {0}|木曜 {0}|목 {0}
周五 {0}|Fri {0}|週五 {0}|金曜 {0}|금 {0}
周六 {0}|Sat {0}|週六 {0}|土曜 {0}|토 {0}
{0}月{1}日 {2}|{1} {3} {2}|{0}月{1}日 {2}|{0}月{1}日 {2}|{0}월 {1}일 {2}
5小时|5h|5小時|5時間|5시간
5时|5h|5時|5h|5h
日|Day|日|日|일
周|Wk|週|週|주
月|Mo|月|月|월
剩余|Left|剩餘|残り|남음
额外|Extra|額外|追加|추가
检查更新|Check for updates|檢查更新|更新を確認|업데이트 확인
自动检查更新|Check for updates automatically|自動檢查更新|更新を自動で確認|자동으로 업데이트 확인
更新到 {0}|Update to {0}|更新到 {0}|{0} に更新|{0}(으)로 업데이트
有新版本 {0}，更新时会自动重开|Version {0} is available. AiDeck reopens after the update|有新版本 {0}，更新時會自動重開|新しいバージョン {0} があります。更新後に自動で開き直します|새 버전 {0}이(가) 있습니다. 업데이트 후 자동으로 다시 열립니다
有新版本 {0}|Version {0} is available|有新版本 {0}|新しいバージョン {0} があります|새 버전 {0}이(가) 있습니다
现在更新|Update now|現在更新|今すぐ更新|지금 업데이트
打开下载页|Open download page|打開下載頁|ダウンロードページを開く|다운로드 페이지 열기
已经是最新版本 {0}|You have the latest version, {0}|已經是最新版本 {0}|最新バージョンです（{0}）|최신 버전입니다 ({0})
正在下载 {0}%|Downloading {0}%|正在下載 {0}%|ダウンロード中 {0}%|다운로드 중 {0}%
正在更新，马上重新打开|Updating. AiDeck will reopen in a moment|正在更新，馬上重新打開|更新中です。まもなく開き直します|업데이트 중입니다. 곧 다시 열립니다
检查更新失败：|Could not check for updates: |檢查更新失敗：|更新を確認できませんでした：|업데이트를 확인하지 못했습니다: 
更新失败：|Update failed: |更新失敗：|更新に失敗しました：|업데이트 실패: 
发布页缺少校验文件|The release has no checksum file|發佈頁缺少校驗檔|リリースにチェックサムがありません|릴리스에 체크섬 파일이 없습니다
文件大小不对|The file size is wrong|檔案大小不對|ファイルサイズが正しくありません|파일 크기가 올바르지 않습니다
下载的文件校验不通过，没有安装|The download did not match its checksum and was not installed|下載的檔案校驗不通過，沒有安裝|チェックサムが一致しないため、インストールしませんでした|체크섬이 일치하지 않아 설치하지 않았습니다
剩 {0}|{0} left|剩 {0}|残り {0}|{0} 남음
额外 {0}|extra {0}|額外 {0}|追加 {0}|추가 {0}
{0} 重置|resets {0}|{0} 重置|{0} リセット|{0} 초기화
{0}：剩余 {1}|{0}: {1} left|{0}：剩餘 {1}|{0}：残り {1}|{0}: {1} 남음
额外 token 剩余 {0}|Extra tokens left: {0}|額外 token 剩餘 {0}|追加トークン残り {0}|추가 토큰 {0} 남음
本地时间，读取于 {0}|Local time, read at {0}|本地時間，讀取於 {0}|現地時刻・{0} に取得|현지 시간, {0}에 읽음
";
    }
}
