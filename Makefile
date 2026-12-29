# Atalhos de compilação. Rode `make` ou `make help` para ver os alvos.
DOTNET ?= dotnet
ARTIFACTS ?= artifacts/switch
SWITCH_BUILD_DIR ?= $(HOME)/switch-build
JOBS ?= 3

WEB_DIR := $(ARTIFACTS)/test-web
WIN_DIR := $(ARTIFACTS)/test-win-x64
LINUX_DIR := $(ARTIFACTS)/test-linux-x64
PREVIEW_DIR ?= artifacts/preview-web
PRESET ?=
ifneq ($(strip $(PRESET)),)
include presets/$(PRESET).mk
endif
QUERY ?= $(PRESET_QUERY)

.PHONY: all help web windows linux switch test clean preset-list preset-web

all: web windows linux switch

help:
	@echo "Alvos:"
	@echo "  make web      - jogo web em $(WEB_DIR) e zip $(ARTIFACTS)/monstro-de-dados-2-web.zip"
	@echo "  make windows  - jogo Windows x64 em $(WIN_DIR) e zip $(ARTIFACTS)/monstro-de-dados-2-windows-x64.zip"
	@echo "  make linux    - jogo Linux x64 em $(LINUX_DIR) e zip $(ARTIFACTS)/monstro-de-dados-2-linux-x64.zip"
	@echo "  make switch   - .nro do Switch em $(ARTIFACTS)/monstro-de-dados-2.nro (usa $(SWITCH_BUILD_DIR))"
	@echo "  make all      - os quatro builds"
	@echo "  make test     - todos os testes (tools/test.sh)"
	@echo "  make preset-list - catálogo de inícios personalizados em presets/*.mk"
	@echo "  make preset-web PRESET=<nome> - build web do preset em $(PREVIEW_DIR); use a skill inicio-personalizado"
	@echo "  make preset-web QUERY=<consulta> PRESET_NAME=<nome> - build de um preset sem salvar no catálogo"
	@echo "  make clean    - apaga as pastas e zips de web/windows/linux em $(ARTIFACTS)"
	@echo "Variáveis: ARTIFACTS, SWITCH_BUILD_DIR, JOBS, DOTNET, PRESET, QUERY"

preset-list:
	@echo "Presets disponíveis (use PRESET=<nome>):"
	@for f in presets/*.mk; do \
		n=$$(basename $$f .mk); \
		name=$$(sed -n 's/^PRESET_NAME *:= *//p' $$f | head -1); \
		desc=$$(sed -n 's/^PRESET_DESC *:= *//p' $$f | head -1); \
		query=$$(sed -n 's/^PRESET_QUERY *:= *//p' $$f | head -1); \
		echo "  $$n - $$name"; \
		echo "      $$desc"; \
		echo "      consulta: ?teste=$$query"; \
	done

preset-web:
	@test -n "$(strip $(QUERY))" || (echo "Escolha PRESET=<nome> (veja make preset-list) ou passe QUERY=tempo,poderes,nivel,protocolos,nivel"; exit 1)
	$(MAKE) web
	rm -rf $(PREVIEW_DIR)
	mkdir -p $(PREVIEW_DIR)
	cp -a $(WEB_DIR)/. $(PREVIEW_DIR)/
	@echo "Preset: $(if $(PRESET_NAME),$(PRESET_NAME),Personalizado)"
	@echo "Descrição: $(PRESET_DESC)"
	@echo "Pasta: $(PREVIEW_DIR)"
	@echo "Consulta: ?teste=$(QUERY)"

web:
	$(DOTNET) publish src/Game.Web -c Release --nologo
	rm -rf $(WEB_DIR)
	mkdir -p $(WEB_DIR)
	cp -a src/Game.Web/bin/Release/net10.0/browser-wasm/AppBundle/. $(WEB_DIR)/
	python3 tools/package.py $(WEB_DIR) $(ARTIFACTS)/monstro-de-dados-2-web.zip web
	@echo "Web: $(WEB_DIR) e $(ARTIFACTS)/monstro-de-dados-2-web.zip"

windows:
	rm -rf $(WIN_DIR)
	$(DOTNET) publish src/Game.Desktop/Game.Desktop.csproj -c Release -r win-x64 --self-contained true -o $(WIN_DIR) --nologo -v q
	python3 tools/package.py $(WIN_DIR) $(ARTIFACTS)/monstro-de-dados-2-windows-x64.zip windows
	@echo "Windows: $(WIN_DIR) e $(ARTIFACTS)/monstro-de-dados-2-windows-x64.zip"

linux:
	rm -rf $(LINUX_DIR)
	$(DOTNET) publish src/Game.Desktop/Game.Desktop.csproj -c Release -r linux-x64 --self-contained true -o $(LINUX_DIR) --nologo -v q
	python3 tools/package.py $(LINUX_DIR) $(ARTIFACTS)/monstro-de-dados-2-linux-x64.zip linux
	@echo "Linux: $(LINUX_DIR) e $(ARTIFACTS)/monstro-de-dados-2-linux-x64.zip"

switch:
	SWITCH_BUILD_DIR="$(SWITCH_BUILD_DIR)" JOBS="$(JOBS)" tools/switch/build.sh
	mkdir -p $(ARTIFACTS)
	cp "$(SWITCH_BUILD_DIR)/out/nro/monstro-de-dados-2.nro" "$(ARTIFACTS)/monstro-de-dados-2.nro"
	@if [ -f "$(SWITCH_BUILD_DIR)/out/diag/monstro-de-dados-2-diag.nro" ]; then cp "$(SWITCH_BUILD_DIR)/out/diag/monstro-de-dados-2-diag.nro" "$(ARTIFACTS)/monstro-de-dados-2-diag.nro"; fi
	@echo "Switch: $(ARTIFACTS)/monstro-de-dados-2.nro"

test:
	tools/test.sh

clean:
	rm -rf $(WEB_DIR) $(WIN_DIR) $(LINUX_DIR) \
		$(ARTIFACTS)/monstro-de-dados-2-web.zip \
		$(ARTIFACTS)/monstro-de-dados-2-windows-x64.zip \
		$(ARTIFACTS)/monstro-de-dados-2-linux-x64.zip
