namespace GameFoundation.InputSupport
{
    internal static class ControllerPrompts
    {
        private static int Language => GameFoundation.Localization.LocalizationService.Instance?.Language switch {"ru"=>0,"de"=>2,"fr"=>3,"it"=>4,"es-ES"=>5,"pt-BR"=>6,"zh-Hans"=>7,_=>1};
        internal static string Camera => new[]{"Камера: левый стик","Camera: left stick","Kamera: linker Stick","Caméra : stick gauche","Telecamera: stick sinistro","Cámara: stick izquierdo","Câmera: analógico esquerdo","镜头：左摇杆"}[Language];
        internal static string Zoom => "{control:Zoom} + " + new[]{"Левый стик вверх/вниз: приблизь и отдали камеру","Left stick up/down: zoom in and out","Linker Stick hoch/runter: hinein- und herauszoomen","Stick gauche haut/bas : zoom avant et arrière","Stick sinistro su/giù: avvicina e allontana","Stick izquierdo arriba/abajo: acerca y aleja","Analógico esquerdo cima/baixo: aproxime e afaste","左摇杆上下：放大和缩小"}[Language];
        internal static string Slots => new[]{"Выберите оружие и нажмите {control:Confirm} на ячейке. Первая ячейка выключает оружие.","Choose a weapon, then press {control:Confirm} on a slot. The first slot turns weapons off.","Waffe wählen, dann {control:Confirm} auf einem Platz drücken. Der erste Platz schaltet Waffen aus.","Choisissez une arme, puis appuyez sur {control:Confirm} sur un emplacement. Le premier désactive les armes.","Scegli un'arma, poi premi {control:Confirm} su uno slot. Il primo disattiva le armi.","Elige un arma y pulsa {control:Confirm} en una casilla. La primera desactiva las armas.","Escolha uma arma e pressione {control:Confirm} em um espaço. O primeiro desativa as armas.","选择武器，然后在栏位上按 {control:Confirm}。第一个栏位关闭武器。"}[Language];
    }
}
