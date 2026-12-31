# Ícone de Obras, a partir do desenho em docs/interface/obras.svg:
# godot --headless --path godot -s ../ferramentas/icone_obras.gd
extends SceneTree

func _initialize():
	var raiz := ProjectSettings.globalize_path("res://").path_join("..")
	var imagem := Image.new()
	imagem.load_svg_from_string(FileAccess.get_file_as_string(raiz.path_join("docs/interface/obras.svg")), 256.0 / 48.0)
	print(imagem.get_size(), " ", imagem.save_png(raiz.path_join("mods/base/interface/icones/obras.png")))
	quit()
