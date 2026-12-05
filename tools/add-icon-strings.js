const fs = require("fs");
const path = require("path");
const dir = path.join("HsbgCardLookup", "data", "ui");

// Keys added (or rewording an existing one) for the "small icon, like Timewarp" round.
const T = {
  en: {
    "trackedShop.arrangeDemo": "Sample: this is how a tracked card in the shop looks",
    "trackedShop.fold": "Click to fold back to the icon",
    "trinketOffer.unfold": "Trinkets on offer — click to see them",
    "settings.trinkets.pinOffer": "Keep it as a small icon until the pick is made",
    "settings.trinkets.pinOfferOn": "The pick prompt stays as a small icon.",
    "settings.trinkets.pinOfferOff": "The pick prompt fades after a few seconds.",
    "settings.trinkets.pinOfferHint": "The icon sits where the shop alert sits (Settings → Card Search → Position). Click the icon to unfold the names, click the title to fold it again.",
    "settings.darkGifts.alwaysOn": "Always show the “?” icon",
    "settings.darkGifts.alwaysOnOn": "The Dark Gift icon is always up.",
    "settings.darkGifts.alwaysOnOff": "The Dark Gift icon comes and goes with the gifts.",
    "settings.darkGifts.alwaysOnHint": "Like the Timewarp box when it is closed: a small icon stays in the corner of the board and a click opens the list. The panel is never pinned open — the icon is what stays.",
  },
  "zh-cn": {
    "trackedShop.arrangeDemo": "示例：追踪的卡牌出现在商店时，这里弹出提示",
    "trackedShop.fold": "点击收回小图标",
    "trinketOffer.unfold": "饰品三选一 · 点击展开",
    "settings.trinkets.pinOffer": "常驻成小图标，直到选完饰品",
    "settings.trinkets.pinOfferOn": "三选一提示改为常驻小图标。",
    "settings.trinkets.pinOfferOff": "三选一提示几秒后自动消失。",
    "settings.trinkets.pinOfferHint": "小图标跟着商店提示条走（设置 → 卡牌搜索 → 调整位置）。点图标展开饰品名，点标题收回。",
    "settings.darkGifts.alwaysOn": "常驻显示「?」小图标",
    "settings.darkGifts.alwaysOnOn": "黑暗之赐小图标一直显示。",
    "settings.darkGifts.alwaysOnOff": "黑暗之赐小图标随礼物出现和消失。",
    "settings.darkGifts.alwaysOnHint": "像收起后的时空扭曲框一样：棋盘角落留一个小图标，点一下打开列表。不会一直占着屏幕的是面板——常驻的是这个小图标。",
  },
  "zh-tw": {
    "trackedShop.arrangeDemo": "範例：追蹤的卡牌出現在商店時，這裡會彈出提示",
    "trackedShop.fold": "點擊收回小圖示",
    "trinketOffer.unfold": "飾品三選一 · 點擊展開",
    "settings.trinkets.pinOffer": "常駐成小圖示，直到選完飾品",
    "settings.trinkets.pinOfferOn": "三選一提示改為常駐小圖示。",
    "settings.trinkets.pinOfferOff": "三選一提示幾秒後自動消失。",
    "settings.trinkets.pinOfferHint": "小圖示跟著商店提示條走（設定 → 卡牌搜尋 → 調整位置）。點圖示展開飾品名稱，點標題收回。",
    "settings.darkGifts.alwaysOn": "常駐顯示「?」小圖示",
    "settings.darkGifts.alwaysOnOn": "黑暗之賜小圖示一直顯示。",
    "settings.darkGifts.alwaysOnOff": "黑暗之賜小圖示隨禮物出現和消失。",
    "settings.darkGifts.alwaysOnHint": "像收起後的時空扭曲框一樣：棋盤角落留一個小圖示，點一下打開列表。不會一直佔著螢幕的是面板——常駐的是這個小圖示。",
  },
  ja: {
    "trackedShop.arrangeDemo": "例：追跡カードが店に並ぶと、ここに通知が出ます",
    "trackedShop.fold": "クリックで小アイコンに戻す",
    "trinketOffer.unfold": "トリンケット三択・クリックで展開",
    "settings.trinkets.pinOffer": "選択が終わるまで小アイコンで常駐",
    "settings.trinkets.pinOfferOn": "三択の通知を常駐アイコンにしました。",
    "settings.trinkets.pinOfferOff": "三択の通知は数秒で消えます。",
    "settings.trinkets.pinOfferHint": "アイコンは店の通知と同じ位置です（設定 → カード検索 → 位置を調整）。アイコンをクリックで名前を展開、見出しをクリックで折りたたみ。",
    "settings.darkGifts.alwaysOn": "「?」アイコンを常に表示",
    "settings.darkGifts.alwaysOnOn": "闇の贈り物のアイコンを常に表示します。",
    "settings.darkGifts.alwaysOnOff": "闇の贈り物のアイコンは贈り物に合わせて表示されます。",
    "settings.darkGifts.alwaysOnHint": "閉じたタイムワープ枠のように：盤面の隅に小さいアイコンが残り、クリックでリストが開きます。パネルが固定されるのではなく、アイコンが残ります。",
  },
  ko: {
    "trackedShop.arrangeDemo": "예시: 추적 카드가 상점에 나오면 여기에 알림이 표시됩니다",
    "trackedShop.fold": "클릭하면 작은 아이콘으로 접힙니다",
    "trinketOffer.unfold": "장신구 세 장 중 선택 · 클릭하면 펼침",
    "settings.trinkets.pinOffer": "선택이 끝날 때까지 작은 아이콘으로 유지",
    "settings.trinkets.pinOfferOn": "선택 알림을 상시 아이콘으로 표시합니다.",
    "settings.trinkets.pinOfferOff": "선택 알림은 몇 초 후 사라집니다.",
    "settings.trinkets.pinOfferHint": "아이콘은 상점 알림과 같은 위치입니다(설정 → 카드 검색 → 위치 조정). 아이콘을 누르면 이름이 펼쳐지고, 제목을 누르면 접힙니다.",
    "settings.darkGifts.alwaysOn": "「?」 아이콘 항상 표시",
    "settings.darkGifts.alwaysOnOn": "어둠의 선물 아이콘이 항상 표시됩니다.",
    "settings.darkGifts.alwaysOnOff": "어둠의 선물 아이콘은 선물에 따라 나타났다 사라집니다.",
    "settings.darkGifts.alwaysOnHint": "접힌 시간왜곡 상자처럼: 보드 모서리에 작은 아이콘이 남고, 누르면 목록이 열립니다. 패널이 고정되는 것이 아니라 아이콘이 남습니다.",
  },
  de: {
    "trackedShop.arrangeDemo": "Beispiel: so sieht eine verfolgte Karte im Laden aus",
    "trackedShop.fold": "Klicken, um wieder zum Symbol zu falten",
    "trinketOffer.unfold": "Drei Trinkets zur Wahl – klicken zum Aufklappen",
    "settings.trinkets.pinOffer": "Bis zur Wahl als kleines Symbol stehen lassen",
    "settings.trinkets.pinOfferOn": "Der Wahl-Hinweis bleibt als kleines Symbol stehen.",
    "settings.trinkets.pinOfferOff": "Der Wahl-Hinweis blendet nach ein paar Sekunden aus.",
    "settings.trinkets.pinOfferHint": "Das Symbol sitzt dort, wo der Laden-Hinweis sitzt (Einstellungen → Kartensuche → Position). Klicken auf das Symbol zeigt die Namen, Klicken auf den Titel faltet sie wieder.",
    "settings.darkGifts.alwaysOn": "Das „?“-Symbol immer zeigen",
    "settings.darkGifts.alwaysOnOn": "Das Dark-Gift-Symbol ist immer sichtbar.",
    "settings.darkGifts.alwaysOnOff": "Das Dark-Gift-Symbol erscheint und verschwindet mit den Gaben.",
    "settings.darkGifts.alwaysOnHint": "Wie die geschlossene Zeitwirbel-Box: ein kleines Symbol bleibt in der Ecke des Spielbretts, ein Klick öffnet die Liste. Nicht das Panel bleibt stehen, sondern das Symbol.",
  },
  es: {
    "trackedShop.arrangeDemo": "Ejemplo: así se ve una carta marcada en la tienda",
    "trackedShop.fold": "Clic para volver al icono",
    "trinketOffer.unfold": "Tres objetos entre los que elegir: clic para desplegar",
    "settings.trinkets.pinOffer": "Mantenerlo como icono pequeño hasta elegir",
    "settings.trinkets.pinOfferOn": "El aviso de elección queda como icono pequeño.",
    "settings.trinkets.pinOfferOff": "El aviso de elección se desvanece a los pocos segundos.",
    "settings.trinkets.pinOfferHint": "El icono va donde va el aviso de la tienda (Ajustes → Buscar cartas → Posición). Clic en el icono para ver los nombres, clic en el título para plegarlo.",
    "settings.darkGifts.alwaysOn": "Mostrar siempre el icono «?»",
    "settings.darkGifts.alwaysOnOn": "El icono de Don oscuro está siempre visible.",
    "settings.darkGifts.alwaysOnOff": "El icono de Don oscuro aparece y desaparece con los dones.",
    "settings.darkGifts.alwaysOnHint": "Como la caja de Distorsión temporal cerrada: un icono pequeño se queda en la esquina del tablero y un clic abre la lista. No se fija el panel, se fija el icono.",
  },
  "es-mx": {
    "trackedShop.arrangeDemo": "Ejemplo: así se ve una carta marcada en la tienda",
    "trackedShop.fold": "Clic para volver al icono",
    "trinketOffer.unfold": "Tres objetos entre los que elegir: clic para desplegar",
    "settings.trinkets.pinOffer": "Mantenerlo como icono pequeño hasta elegir",
    "settings.trinkets.pinOfferOn": "El aviso de elección queda como icono pequeño.",
    "settings.trinkets.pinOfferOff": "El aviso de elección se desvanece a los pocos segundos.",
    "settings.trinkets.pinOfferHint": "El icono va donde va el aviso de la tienda (Ajustes → Buscar cartas → Posición). Clic en el icono para ver los nombres, clic en el título para plegarlo.",
    "settings.darkGifts.alwaysOn": "Mostrar siempre el icono «?»",
    "settings.darkGifts.alwaysOnOn": "El icono de Don oscuro está siempre visible.",
    "settings.darkGifts.alwaysOnOff": "El icono de Don oscuro aparece y desaparece con los dones.",
    "settings.darkGifts.alwaysOnHint": "Como la caja de Distorsión temporal cerrada: un icono pequeño se queda en la esquina del tablero y un clic abre la lista. No se fija el panel, se fija el icono.",
  },
  fr: {
    "trackedShop.arrangeDemo": "Exemple : voilà à quoi ressemble une carte suivie en boutique",
    "trackedShop.fold": "Cliquer pour replier en icône",
    "trinketOffer.unfold": "Trois bijoux au choix — cliquer pour déplier",
    "settings.trinkets.pinOffer": "Garder en petite icône jusqu'au choix",
    "settings.trinkets.pinOfferOn": "L'alerte de choix reste en petite icône.",
    "settings.trinkets.pinOfferOff": "L'alerte de choix s'efface après quelques secondes.",
    "settings.trinkets.pinOfferHint": "L'icône se place là où se place l'alerte boutique (Paramètres → Recherche de cartes → Position). Cliquer sur l'icône déplie les noms, cliquer sur le titre replie.",
    "settings.darkGifts.alwaysOn": "Toujours afficher l'icône « ? »",
    "settings.darkGifts.alwaysOnOn": "L'icône Don ténébreux est toujours affichée.",
    "settings.darkGifts.alwaysOnOff": "L'icône Don ténébreux apparaît et disparaît avec les dons.",
    "settings.darkGifts.alwaysOnHint": "Comme la boîte Distorsion temporelle repliée : une petite icône reste dans le coin du plateau, un clic ouvre la liste. Ce n'est pas le panneau qui reste, c'est l'icône.",
  },
  it: {
    "trackedShop.arrangeDemo": "Esempio: ecco come appare una carta tracciata in bottega",
    "trackedShop.fold": "Clic per ripiegare nell'icona",
    "trinketOffer.unfold": "Tre manufatti tra cui scegliere — clic per aprire",
    "settings.trinkets.pinOffer": "Tieni come icona piccola fino alla scelta",
    "settings.trinkets.pinOfferOn": "L'avviso di scelta resta come icona piccola.",
    "settings.trinkets.pinOfferOff": "L'avviso di scelta svanisce dopo pochi secondi.",
    "settings.trinkets.pinOfferHint": "L'icona sta dove sta l'avviso della bottega (Impostazioni → Ricerca carte → Posizione). Clic sull'icona per i nomi, clic sul titolo per richiuderla.",
    "settings.darkGifts.alwaysOn": "Mostra sempre l'icona «?»",
    "settings.darkGifts.alwaysOnOn": "L'icona del Dono oscuro è sempre visibile.",
    "settings.darkGifts.alwaysOnOff": "L'icona del Dono oscuro appare e sparisce con i doni.",
    "settings.darkGifts.alwaysOnHint": "Come il riquadro Distorsione temporale chiuso: una piccola icona resta nell'angolo del tabellone e un clic apre l'elenco. Non resta il pannello, resta l'icona.",
  },
  pl: {
    "trackedShop.arrangeDemo": "Przykład: tak wygląda śledzona karta w sklepie",
    "trackedShop.fold": "Kliknij, aby zwinąć do ikony",
    "trinketOffer.unfold": "Trzy klejnoty do wyboru — kliknij, aby rozwinąć",
    "settings.trinkets.pinOffer": "Zostaw jako małą ikonę do wyboru",
    "settings.trinkets.pinOfferOn": "Podpowiedź wyboru zostaje jako mała ikona.",
    "settings.trinkets.pinOfferOff": "Podpowiedź wyboru znika po kilku sekundach.",
    "settings.trinkets.pinOfferHint": "Ikona stoi tam, gdzie alert sklepu (Ustawienia → Szukanie kart → Pozycja). Klik na ikonie rozwija nazwy, klik na tytule zwija.",
    "settings.darkGifts.alwaysOn": "Zawsze pokazuj ikonę „?”",
    "settings.darkGifts.alwaysOnOn": "Ikona Mrocznego daru jest zawsze widoczna.",
    "settings.darkGifts.alwaysOnOff": "Ikona Mrocznego daru pojawia się i znika razem z darami.",
    "settings.darkGifts.alwaysOnHint": "Jak zamknięte pudełko Zakrzywienia czasu: mała ikona zostaje w rogu planszy, a klik otwiera listę. Nie panel zostaje — ikona.",
  },
  pt: {
    "trackedShop.arrangeDemo": "Exemplo: é assim que uma carta marcada aparece na loja",
    "trackedShop.fold": "Clique para voltar ao ícone",
    "trinketOffer.unfold": "Três adornos para escolher — clique para abrir",
    "settings.trinkets.pinOffer": "Manter como ícone pequeno até a escolha",
    "settings.trinkets.pinOfferOn": "O aviso de escolha fica como ícone pequeno.",
    "settings.trinkets.pinOfferOff": "O aviso de escolha some depois de alguns segundos.",
    "settings.trinkets.pinOfferHint": "O ícone fica onde fica o aviso da loja (Configurações → Buscar cartas → Posição). Clique no ícone para ver os nomes, clique no título para recolher.",
    "settings.darkGifts.alwaysOn": "Mostrar sempre o ícone “?”",
    "settings.darkGifts.alwaysOnOn": "O ícone do Dom Sombrio fica sempre visível.",
    "settings.darkGifts.alwaysOnOff": "O ícone do Dom Sombrio aparece e desaparece com os dons.",
    "settings.darkGifts.alwaysOnHint": "Como a caixa de Distorção Temporal fechada: um ícone pequeno fica no canto do tabuleiro e um clique abre a lista. Não é o painel que fica, é o ícone.",
  },
  th: {
    "trackedShop.arrangeDemo": "ตัวอย่าง: การ์ดที่ติดตามจะขึ้นแบบนี้เมื่ออยู่ในร้าน",
    "trackedShop.fold": "คลิกเพื่อย่อกลับเป็นไอคอน",
    "trinketOffer.unfold": "เลือกของวิเศษสามชิ้น — คลิกเพื่อกาง",
    "settings.trinkets.pinOffer": "คงเป็นไอคอนเล็กจนกว่าจะเลือกเสร็จ",
    "settings.trinkets.pinOfferOn": "ข้อความเตือนการเลือกจะคงเป็นไอคอนเล็ก",
    "settings.trinkets.pinOfferOff": "ข้อความเตือนการเลือกจะจางหายในไม่กี่วินาที",
    "settings.trinkets.pinOfferHint": "ไอคอนอยู่ตำแหน่งเดียวกับข้อความเตือนร้านค้า (ตั้งค่า → ค้นหาการ์ด → ตำแหน่ง) คลิกไอคอนเพื่อกางชื่อ คลิกหัวข้อเพื่อย่อกลับ",
    "settings.darkGifts.alwaysOn": "แสดงไอคอน “?” ตลอดเวลา",
    "settings.darkGifts.alwaysOnOn": "ไอคอนของขวัญมืดจะแสดงตลอด",
    "settings.darkGifts.alwaysOnOff": "ไอคอนของขวัญมืดจะขึ้นและหายตามของขวัญ",
    "settings.darkGifts.alwaysOnHint": "เหมือนกล่องไทม์วาร์ปที่หุบไว้: ไอคอนเล็กจะอยู่ที่มุมกระดาน คลิกแล้วเปิดรายการ แผงไม่ถูกปักไว้ ไอคอนต่างหากที่อยู่",
  },
  uk: {
    "trackedShop.arrangeDemo": "Приклад: так виглядає відстежена карта в крамниці",
    "trackedShop.fold": "Клацніть, щоб згорнути в іконку",
    "trinketOffer.unfold": "Три оздоби на вибір — клацніть, щоб розгорнути",
    "settings.trinkets.pinOffer": "Тримати як маленьку іконку до вибору",
    "settings.trinkets.pinOfferOn": "Підказка вибору лишається маленькою іконкою.",
    "settings.trinkets.pinOfferOff": "Підказка вибору зникає за кілька секунд.",
    "settings.trinkets.pinOfferHint": "Іконка стоїть там, де підказка крамниці (Налаштування → Пошук карт → Позиція). Клац по іконці розгортає назви, клац по заголовку згортає.",
    "settings.darkGifts.alwaysOn": "Завжди показувати іконку «?»",
    "settings.darkGifts.alwaysOnOn": "Іконка Темного дарунка завжди видно.",
    "settings.darkGifts.alwaysOnOff": "Іконка Темного дарунка з'являється й зникає разом із дарунками.",
    "settings.darkGifts.alwaysOnHint": "Як закрита рамка Викривлення часу: маленька іконка лишається в куті дошки, клац відкриває список. Лишається не панель, а іконка.",
  },
};

// Where each new key goes (after which key), so the file keeps its grouping.
const anchor = {
  "trackedShop.arrangeDemo": "trackedShop.alert",
  "trackedShop.fold": "trackedShop.alert",
  "trinketOffer.unfold": "trinketOffer.alert",
  "settings.trinkets.pinOffer": "settings.trinkets.footer",
  "settings.trinkets.pinOfferOn": "settings.trinkets.footer",
  "settings.trinkets.pinOfferOff": "settings.trinkets.footer",
  "settings.trinkets.pinOfferHint": "settings.trinkets.footer",
  "settings.darkGifts.alwaysOn": "settings.darkGifts.autoOpenOff",
  "settings.darkGifts.alwaysOnOn": "settings.darkGifts.autoOpenOff",
  "settings.darkGifts.alwaysOnOff": "settings.darkGifts.autoOpenOff",
  "settings.darkGifts.alwaysOnHint": "settings.darkGifts.autoOpenOff",
};

const files = fs.readdirSync(dir).filter((f) => f.endsWith(".json"));
let bad = 0;
for (const file of files) {
  const web = file.replace(/\.json$/, "");
  const table = T[web];
  if (!table) { console.error(`${file}: no strings supplied`); bad++; continue; }
  const p = path.join(dir, file);
  const raw = JSON.parse(fs.readFileSync(p, "utf8"));
  const out = {};
  const pending = {};   // anchor -> keys to insert after it
  for (const k of Object.keys(table)) (pending[anchor[k]] = pending[anchor[k]] || []).push(k);

  for (const [k, v] of Object.entries(raw)) {
    if (k in table) { out[k] = table[k]; continue; }     // a reworded existing key
    out[k] = v;
    for (const add of pending[k] || []) out[add] = table[add];
  }
  for (const k of Object.keys(table)) if (!(k in out)) { out[k] = table[k]; }   // anchor absent: append

  fs.writeFileSync(p, JSON.stringify(out, null, 2) + "\n", "utf8");
}
console.log(bad ? `FAILED (${bad})` : "written: " + files.length + " catalogs");
