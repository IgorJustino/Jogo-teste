# Ícones feitos de desenhos em docs/interface: obras.svg, limpar.svg e reparar.svg.
# godot --headless --path godot -s ../ferramentas/icone_obras.gd
extends SceneTree

func _initialize():
	var raiz := ProjectSettings.globalize_path("res://").path_join("..")
	for nome in ["obras", "limpar", "reparar"]:
		var imagem := Image.new()
		imagem.load_svg_from_string(FileAccess.get_file_as_string(raiz.path_join("docs/interface/%s.svg" % nome)), 256.0 / 48.0)
		print(nome, " ", imagem.get_size(), " ", imagem.save_png(raiz.path_join("mods/base/interface/icones/%s.png" % nome)))
	quit()
