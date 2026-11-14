using GameFoundation.Localization;
namespace GameFoundation.InputSupport
{
    public static class ControlsText
    {
        public static string Get(string key)
        {
            string[] languages = { "ru", "en", "de", "fr", "es-ES", "it", "pt-BR", "zh-Hans" };
            int i = System.Array.IndexOf(languages, LocalizationService.Instance?.Language ?? "ru");
            if (i < 0) i = 1;
            string text = key switch
            {
                "General" => "Общие|General|Allgemein|Général|General|Generali|Geral|常规",
                "Controls" => "Управление|Controls|Steuerung|Commandes|Controles|Comandi|Controles|操作",
                "Keyboard" => "Клавиатура и мышь|Keyboard and mouse|Tastatur und Maus|Clavier et souris|Teclado y ratón|Tastiera e mouse|Teclado e mouse|键盘和鼠标",
                "Gamepad" => "Геймпад|Gamepad|Controller|Manette|Mando|Controller|Controle|手柄",
                "Disconnected" => "Геймпад не подключён|No gamepad connected|Kein Controller verbunden|Aucune manette connectée|Mando desconectado|Controller non connesso|Controle desconectado|未连接手柄",
                "Automatic" => "Способ управления меняется автоматически|Input switches automatically|Eingabe wechselt automatisch|Changement automatique des commandes|Cambio de control automático|Cambio dei comandi automatico|Troca automática dos controles|自动切换输入设备",
                "Reset" => "По умолчанию|Restore defaults|Standardbelegung|Réinitialiser|Restablecer|Ripristina|Restaurar|恢复默认",
                "Capture" => "Нажми новую кнопку. Esc – отмена; ожидание 15 с.|Press a new button. Esc cancels; 15 s timeout.|Neue Taste drücken. Esc: Abbruch; 15 s Wartezeit.|Appuyez sur une touche. Esc annule ; délai de 15 s.|Pulsa un botón. Esc cancela; espera de 15 s.|Premi un pulsante. Esc annulla; attesa di 15 s.|Pressione um botão. Esc cancela; limite de 15 s.|按下新按键。Esc 取消；15 秒后超时。",
                "Swap" => "Нажми кнопку справа, чтобы изменить. Занятые кнопки меняются местами.|Select a button to rebind. Used buttons swap assignments.|Taste rechts wählen. Belegte Tasten tauschen ihre Zuordnung.|Choisissez une touche. Les affectations existantes sont échangées.|Elige un botón. Las asignaciones ocupadas se intercambian.|Scegli un pulsante. Le assegnazioni occupate si scambiano.|Escolha um botão. Atribuições existentes são trocadas.|选择右侧按键以修改。已使用的按键会交换功能。",
                "Cursor" => "Перемещение курсора|Move cursor|Cursor bewegen|Déplacer le curseur|Mover cursor|Muovi cursore|Mover cursor|移动光标",
                "Camera" => "Камера / прокрутка списка под курсором|Camera / scroll list under cursor|Kamera / Liste unter Cursor scrollen|Caméra / défiler la liste sous le curseur|Cámara / desplazar lista bajo cursor|Telecamera / scorri elenco sotto il cursore|Câmera / rolar lista sob o cursor|镜头 / 滚动光标下的列表",
                "Confirm" => "Нажать / удерживать / перетащить|Click / hold / drag|Klicken / halten / ziehen|Cliquer / maintenir / glisser|Pulsar / mantener / arrastrar|Premi / tieni / trascina|Clicar / segurar / arrastar|点击 / 按住 / 拖动",
                "Context" => "Защитный режим / перетаскивание камеры|Defense mode / drag camera|Verteidigung / Kamera ziehen|Défense / déplacer la caméra|Defensa / arrastrar cámara|Difesa / trascina telecamera|Defesa / arrastar câmera|防守模式 / 拖动镜头",
                "Back" => "Назад / закрыть окно|Back / close window|Zurück / Fenster schließen|Retour / fermer la fenêtre|Volver / cerrar ventana|Indietro / chiudi finestra|Voltar / fechar janela|返回 / 关闭窗口",
                "Menu" => "Меню / закрыть окно|Menu / close window|Menü / Fenster schließen|Menu / fermer la fenêtre|Menú / cerrar ventana|Menu / chiudi finestra|Menu / fechar janela|菜单 / 关闭窗口",
                "Pause" => "Пауза / продолжить|Pause / resume|Pause / fortsetzen|Pause / reprendre|Pausa / continuar|Pausa / riprendi|Pausa / continuar|暂停 / 继续",
                "PreviousWeapon" => "Предыдущее оружие|Previous weapon|Vorherige Waffe|Arme précédente|Arma anterior|Arma precedente|Arma anterior|上一件武器",
                "NextWeapon" => "Следующее оружие|Next weapon|Nächste Waffe|Arme suivante|Arma siguiente|Arma successiva|Próxima arma|下一件武器",
                "WeaponOff" => "Выключить оружие башни|Disable tower weapon|Turmwaffe ausschalten|Désactiver l'arme de la tour|Desactivar arma de torre|Disattiva arma della torre|Desativar arma da torre|关闭塔楼武器",
                "Drag" => "Удерживать луч / перенос правым стиком|Hold light / drag with right stick|Licht halten / mit rechtem Stick bewegen|Maintenir le rayon / déplacer avec stick droit|Sujetar rayo / mover con stick derecho|Tieni il raggio / sposta con stick destro|Segurar feixe / mover com analógico direito|按住光束 / 用右摇杆拖动",
                "Zoom" => "Масштаб – удерживать + левый стик вверх/вниз|Zoom – hold + left stick up/down|Zoom – halten + linker Stick hoch/runter|Zoom – maintenir + stick gauche haut/bas|Zoom – mantener + stick izquierdo arriba/abajo|Zoom – tieni + stick sinistro su/giù|Zoom – segurar + analógico esquerdo cima/baixo|缩放 – 按住并上下移动左摇杆",
                "Precision" => "Точный курсор – удерживать|Precise cursor – hold|Präziser Cursor – halten|Curseur précis – maintenir|Cursor preciso – mantener|Cursore preciso – tieni premuto|Cursor preciso – segurar|精准光标 – 按住",
                "Help" => "Памятка управления|Controls guide|Steuerungshilfe|Guide des commandes|Guía de controles|Guida comandi|Guia de controles|操作指南",
                "NavigateUp" => "Выбор элемента выше|Select element above|Element darüber wählen|Sélectionner au-dessus|Seleccionar arriba|Seleziona sopra|Selecionar acima|选择上方项目",
                "NavigateDown" => "Выбор элемента ниже|Select element below|Element darunter wählen|Sélectionner en dessous|Seleccionar abajo|Seleziona sotto|Selecionar abaixo|选择下方项目",
                "NavigateLeft" => "Выбор элемента слева|Select element to the left|Element links wählen|Sélectionner à gauche|Seleccionar izquierda|Seleziona a sinistra|Selecionar à esquerda|选择左侧项目",
                "NavigateRight" => "Выбор элемента справа|Select element to the right|Element rechts wählen|Sélectionner à droite|Seleccionar derecha|Seleziona a destra|Selecionar à direita|选择右侧项目",
                "MoveCamera" => "Перемещение камеры|Move camera|Kamera bewegen|Déplacer la caméra|Mover cámara|Muovi telecamera|Mover câmera|移动镜头",
                "ZoomScroll" => "Масштаб карты / прокрутка списка|Map zoom / scroll list|Kartenzoom / Liste scrollen|Zoom carte / défiler la liste|Zoom / desplazar lista|Zoom / scorri elenco|Zoom / rolar lista|地图缩放 / 滚动列表",
                "Wheel" => "Колесо мыши|Mouse wheel|Mausrad|Molette|Rueda del ratón|Rotella mouse|Roda do mouse|鼠标滚轮",
                "Weapons" => "Выбор ячейки оружия|Select weapon slot|Waffenplatz wählen|Choisir un emplacement d'arme|Elegir casilla de arma|Scegli slot arma|Escolher espaço de arma|选择武器槽",
                "Speed" => "Скорость боя|Battle speed|Kampfgeschwindigkeit|Vitesse de combat|Velocidad de combate|Velocità battaglia|Velocidade de combate|战斗速度",
                _ => key + "|" + key + "|" + key + "|" + key + "|" + key + "|" + key + "|" + key + "|" + key
            };
            return text.Split('|')[i];
        }
    }
}
