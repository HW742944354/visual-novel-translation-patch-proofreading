# VNTranslate 1.1 - optional, for writable Ren'Py 8 projects.
init 990 python in vnt_bridge:
    import os
    import io
    import json
    import renpy
    directory = renpy.config.gamedir
    def write_local(name, value):
        try:
            path = os.path.join(directory, name)
            with io.open(path + ".tmp", "w", encoding="utf-8") as handle:
                handle.write(value)
            os.replace(path + ".tmp", path)
        except OSError:
            pass

    def export_lines():
        rows = []
        translator = renpy.game.script.translator
        for key, block in translator.default_translates.items():
            for i, node in enumerate(getattr(block, "block", None) or [block]):
                if isinstance(node, renpy.ast.Say) and node.what and not node.filename.startswith("renpy/"):
                    rows.append(dict(Location=key + "/" + str(i), Role=node.who or "", Text=node.what))
        for node in renpy.game.script.namemap.values():
            if isinstance(node, renpy.ast.Menu):
                for i, item in enumerate(node.items):
                    if item[0]:
                        rows.append(dict(Location=node.filename + ":" + str(node.linenumber) + "/" + str(i), Role="Menu", Text=item[0]))
        write_local("vntranslate_lines.vnt", json.dumps(rows, ensure_ascii=False))
    try:
        export_lines()
    except Exception as error:
        write_local("vntranslate_error.txt", str(error))
    try:
        with io.open(os.path.join(directory, "vntranslate_map.json"), encoding="utf-8-sig") as src:
            translations = json.load(src)
    except (OSError, ValueError):
        translations = {}
    def output(text):
        if not isinstance(text, str):
            return text
        if not renpy.exports.predicting():
            write_local("vntranslate_dialogue.txt", text.replace("\n", " "))
        return translations.get(text, text)
    renpy.config.say_menu_text_filters.append(output)
