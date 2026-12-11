"""One-off patch: prompts name the gamepad button (key only when no real controller is connected); get-up and
out-of-range speech built from button words."""
import io, json, os

def sub(path, old, new, count=1):
    s = io.open(path, encoding='utf-8').read()
    assert s.count(old) == count, (path, old[:60], s.count(old))
    s = s.replace(old, new)
    io.open(path, 'w', encoding='utf-8', newline='\n').write(s)

XP = 'src/UndisputedAccess/Input/XInputPads.cs'
sub(XP, '''        private static int Mag(short x, short y)''',
'''        /// <summary>Counts the connected controllers without merging (when the game reads them itself).</summary>
        internal static void Count()
        {
            var s = default(VirtualPad.PadState);
            Merge(ref s, false);
        }

        private static int Mag(short x, short y)''')

MAIN = 'src/UndisputedAccess/Main.cs'
sub(MAIN, '''                    if (Config.PadEnabled && Config.HideOtherPads && VirtualPad.Ready) VirtualPad.HideOtherPads(true);
''', '''                    if (Config.PadEnabled && Config.HideOtherPads && VirtualPad.Ready) VirtualPad.HideOtherPads(true);
                    // Prompts drop the keyboard key while a real controller is connected.
                    else XInputPads.Count();
''')

PR = 'src/UndisputedAccess/UI/Prompts.cs'
sub(PR, '''        private static string Key(string button, string key) => button + " (" + key + ")";''',
'''        /// <summary>Keyboard keys are added to button names only while no real controller is connected.</summary>
        internal static bool KeysShown => Input.XInputPads.Connected == 0;

        private static string Key(string button, string key) => KeysShown ? button + " (" + key + ")" : button;''')
sub(PR, '''    /// and shows them as icons next to labels. Both become the player's keyboard keys here,
    /// with the controller button name first so tutorials that name buttons still make sense.''',
'''    /// and shows them as icons next to labels. Both become the controller button name here, followed by
    /// the player's keyboard key in parentheses while no real controller is connected.''')

GU = 'src/UndisputedAccess/Fight/Getup.cs'
sub(GU, '''                Speech.Say(Loc.L("Get up! Left Shift raises the left marker, Space the right one; they sink when you let go. Keep each inside its moving zone. Ticks on each side: low, hold; high, let go; soft, on target.",
                                 "¡Levántate! Mayúscula izquierda sube el marcador izquierdo y Espacio el derecho; bajan al soltar. Mantén cada uno dentro de su zona móvil. Tics en cada lado: grave, mantén; agudo, suelta; suave, en la zona."));''',
'''                Speech.Say(Loc.L("Get up! ", "¡Levántate! ") + Prompts.ButtonWords("LT") + Loc.L(" raises the left marker, ", " sube el marcador izquierdo y ") + Prompts.ButtonWords("RT") +
                           Loc.L(" the right one; they sink when you let go. Keep each inside its moving zone. Ticks on each side: low, hold; high, let go; soft, on target.",
                                 " el derecho; bajan al soltar. Mantén cada uno dentro de su zona móvil. Tics en cada lado: grave, mantén; agudo, suelta; suave, en la zona."));''')
sub(GU, '''    /// moving target zone and an indicator the player raises by holding the left or right trigger
    /// (Left Shift and Space on the virtual controller); the top bar fills while indicators overlap''',
'''    /// moving target zone and an indicator the player raises by holding the left or right trigger
    /// (LT and RT; Left Shift and Space on the keyboard controller); the top bar fills while indicators overlap''')

FR = 'src/UndisputedAccess/Fight/FightReader.cs'
sub(FR, '''Speech.Fight(Loc.L("Out of range: step in with W", "Fuera de distancia: avanza con W"), "toofar", 1, 2f, true);''',
        '''Speech.Fight(Loc.L("Out of range: step in with ", "Fuera de distancia: avanza con ") + Prompts.ButtonWords("LS Up"), "toofar", 1, 2f, true);''')

# Translations of the new fragments.
T = {
 'de': {'Get up! ': 'Steh auf! ', ' raises the left marker, ': ' hebt die linke Markierung, ',
        ' the right one; they sink when you let go. Keep each inside its moving zone. Ticks on each side: low, hold; high, let go; soft, on target.':
        ' die rechte; sie sinken, wenn du loslässt. Halte jede in ihrer beweglichen Zone. Ticks auf jeder Seite: tief, gedrückt halten; hoch, loslassen; leise, im Ziel.',
        'Out of range: step in with ': 'Außer Reichweite: geh nach vorne mit '},
 'fr': {'Get up! ': 'Relève-toi ! ', ' raises the left marker, ': ' fait monter le repère gauche, ',
        ' the right one; they sink when you let go. Keep each inside its moving zone. Ticks on each side: low, hold; high, let go; soft, on target.':
        ' le droit ; ils redescendent quand tu relâches. Garde chacun dans sa zone mobile. Tics de chaque côté : grave, maintiens ; aigu, relâche ; doux, dans la cible.',
        'Out of range: step in with ': 'Hors de portée : avance avec '},
 'it': {'Get up! ': 'Rialzati! ', ' raises the left marker, ': " alza l'indicatore sinistro, ",
        ' the right one; they sink when you let go. Keep each inside its moving zone. Ticks on each side: low, hold; high, let go; soft, on target.':
        ' quello destro; scendono quando rilasci. Tieni ciascuno dentro la sua zona mobile. Tic su ogni lato: grave, tieni premuto; acuto, rilascia; morbido, nel bersaglio.',
        'Out of range: step in with ': 'Fuori portata: avanza con '},
 'pl': {'Get up! ': 'Wstawaj! ', ' raises the left marker, ': ' podnosi lewy znacznik, ',
        ' the right one; they sink when you let go. Keep each inside its moving zone. Ticks on each side: low, hold; high, let go; soft, on target.':
        ' prawy; opadają, gdy puścisz. Trzymaj każdy w jego ruchomej strefie. Tyknięcia z każdej strony: nisko, trzymaj; wysoko, puść; cicho, w celu.',
        'Out of range: step in with ': 'Poza zasięgiem: podejdź, '},
 'ru': {'Get up! ': 'Вставай! ', ' raises the left marker, ': ' поднимает левый маркер, ',
        ' the right one; they sink when you let go. Keep each inside its moving zone. Ticks on each side: low, hold; high, let go; soft, on target.':
        ' — правый; когда отпускаешь, они опускаются. Держи каждый внутри его движущейся зоны. Щелчки с каждой стороны: низкий — держи; высокий — отпусти; тихий — в зоне.',
        'Out of range: step in with ': 'Слишком далеко: шагни вперёд, '},
 'zh-Hans': {'Get up! ': '起身！', ' raises the left marker, ': '抬起左侧标记，',
        ' the right one; they sink when you let go. Keep each inside its moving zone. Ticks on each side: low, hold; high, let go; soft, on target.':
        '抬起右侧标记；松开后标记会下沉。让每个标记保持在各自移动的区域内。每侧的滴答声：低音，按住；高音，松开；轻柔，正中目标。',
        'Out of range: step in with ': '距离太远：上前，'},
 'zh-Hant': {'Get up! ': '起身！', ' raises the left marker, ': '抬起左側標記，',
        ' the right one; they sink when you let go. Keep each inside its moving zone. Ticks on each side: low, hold; high, let go; soft, on target.':
        '抬起右側標記；放開後標記會下沉。讓每個標記保持在各自移動的區域內。每側的滴答聲：低音，按住；高音，放開；輕柔，正中目標。',
        'Out of range: step in with ': '距離太遠：上前，'},
}
LANG = os.path.join('src', 'UndisputedAccess', 'Lang')
for lang, add in T.items():
    path = os.path.join(LANG, lang + '.json')
    table = json.load(open(path, encoding='utf-8'))
    table.update(add)
    with io.open(path, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(table, f, ensure_ascii=False, indent=1)
        f.write('\n')
print('patched')
