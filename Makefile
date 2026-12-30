# Atalhos de compilação. Rode `make` ou `make help` para ver os alvos.
DOTNET ?= dotnet
ARTIFACTS ?= artifacts
SWITCH_BUILD_DIR ?= $(HOME)/switch-build
JOBS ?= 3
BUILD_VERSION := $(shell tools/version.sh)
BUILD_NUMBER := $(word 1,$(subst -, ,$(patsubst v%,%,$(BUILD_VERSION))))
PUBLISH_VERSION = -p:Version=$(BUILD_NUMBER) -p:InformationalVersion=$(BUILD_VERSION) -p:IncludeSourceRevisionInInformationalVersion=false

WEB_DIR := $(ARTIFACTS)/web
WIN_DIR := $(ARTIFACTS)/windows
LINUX_DIR := $(ARTIFACTS)/linux
SWITCH_DIR := $(ARTIFACTS)/switch
PREVIEW_DIR ?= artifacts/preview-web
PRESET ?=
ifneq ($(strip $(PRESET)),)
include presets/$(PRESET).mk
endif
QUERY ?= $(PRESET_QUERY)
SCENARIO ?= baseline

.PHONY: all help web web-qa windows windows-qa linux linux-qa switch switch-qa test clean preset-list preset-web balance balance-report

all: web windows linux switch

help:
	@echo "Alvos:"
	@echo "  make web      - jogo web em $(WEB_DIR)/app e zip $(WEB_DIR)/monstro-de-dados-2-web.zip"
	@echo "  make web-qa   - jogo web em modo QA (mapas abertos, Debug e Ajustes) na mesma pasta $(WEB_DIR)/app"
	@echo "  make windows  - jogo Windows x64 em $(WIN_DIR)/app e zip $(WIN_DIR)/monstro-de-dados-2-windows-x64.zip"
	@echo "  make windows-qa - jogo Windows x64 de QA (mapas abertos) em $(WIN_DIR)/qa/app e zip $(WIN_DIR)/monstro-de-dados-2-windows-x64-qa.zip"
	@echo "  make linux    - jogo Linux x64 em $(LINUX_DIR)/app e zip $(LINUX_DIR)/monstro-de-dados-2-linux-x64.zip"
	@echo "  make linux-qa - jogo Linux x64 de QA (mapas abertos) em $(LINUX_DIR)/qa/app e zip $(LINUX_DIR)/monstro-de-dados-2-linux-x64-qa.zip"
	@echo "  make switch   - .nro do Switch em $(SWITCH_DIR)/monstro-de-dados-2.nro (usa $(SWITCH_BUILD_DIR))"
	@echo "  make switch-qa - .nro de QA do Switch (mapas abertos, Debug e Ajustes) em $(SWITCH_DIR)/monstro-de-dados-2-qa.nro"
	@echo "  make all      - os quatro builds"
	@echo "  make test     - todos os testes (tools/test.sh)"
	@echo "  make balance SCENARIO=<nome> - laboratório de equilíbrio: roda tools/Balance/scenarios/<nome>.json e grava artifacts/balance/<nome>.csv"
	@echo "  make balance-report SCENARIO=<nome> - gera artifacts/balance/<nome>.html a partir do CSV"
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
	cp -a $(WEB_DIR)/app/. $(PREVIEW_DIR)/
	@echo "Preset: $(if $(PRESET_NAME),$(PRESET_NAME),Personalizado)"
	@echo "Descrição: $(PRESET_DESC)"
	@echo "Pasta: $(PREVIEW_DIR)"
	@echo "Consulta: ?teste=$(QUERY)"

web:
	$(DOTNET) publish src/Game.Web -c Release --nologo $(PUBLISH_VERSION)
	rm -rf $(WEB_DIR)
	mkdir -p $(WEB_DIR)/app
	cp -a src/Game.Web/bin/Release/net10.0/browser-wasm/AppBundle/. $(WEB_DIR)/app/
	sed -i 's|<body>|<body data-version="$(BUILD_VERSION)">|' $(WEB_DIR)/app/index.html
	python3 tools/package.py $(WEB_DIR)/app $(WEB_DIR)/monstro-de-dados-2-web.zip web
	@echo "Web: $(WEB_DIR)/app e $(WEB_DIR)/monstro-de-dados-2-web.zip"

web-qa: web
	@qa_ver=$$(printf '%s\n' "$(BUILD_VERSION)" | sed -E 's/^(v[0-9]+\.[0-9]+\.[0-9]+)-/\1-qa-/'); \
	sed -i "s|<title>|<title>QA - |; s|<body data-version=\"[^\"]*\">|<body data-channel=\"qa\" data-version=\"$$qa_ver\">|" $(WEB_DIR)/app/index.html; \
	grep -q 'data-channel="qa"' $(WEB_DIR)/app/index.html || (echo "erro: index.html sem data-channel qa" >&2; exit 1); \
	python3 tools/package.py $(WEB_DIR)/app $(WEB_DIR)/monstro-de-dados-2-web.zip web
	@echo "Web QA: $(WEB_DIR)/app (data-channel=qa)"

windows:
	rm -rf $(WIN_DIR)
	$(DOTNET) publish src/Game.Desktop/Game.Desktop.csproj -c Release -r win-x64 --self-contained true -o $(WIN_DIR)/app --nologo -v q $(PUBLISH_VERSION)
	python3 tools/package.py $(WIN_DIR)/app $(WIN_DIR)/monstro-de-dados-2-windows-x64.zip windows
	@echo "Windows: $(WIN_DIR)/app e $(WIN_DIR)/monstro-de-dados-2-windows-x64.zip"

windows-qa:
	rm -rf $(WIN_DIR)/qa
	$(DOTNET) publish src/Game.Desktop/Game.Desktop.csproj -c Release -r win-x64 --self-contained true -o $(WIN_DIR)/qa/app --nologo -v q $(PUBLISH_VERSION) -p:DesktopQa=true
	python3 tools/package.py $(WIN_DIR)/qa/app $(WIN_DIR)/monstro-de-dados-2-windows-x64-qa.zip windows
	@echo "Windows QA: $(WIN_DIR)/qa/app e $(WIN_DIR)/monstro-de-dados-2-windows-x64-qa.zip"

linux:
	rm -rf $(LINUX_DIR)
	$(DOTNET) publish src/Game.Desktop/Game.Desktop.csproj -c Release -r linux-x64 --self-contained true -o $(LINUX_DIR)/app --nologo -v q $(PUBLISH_VERSION)
	python3 tools/package.py $(LINUX_DIR)/app $(LINUX_DIR)/monstro-de-dados-2-linux-x64.zip linux
	@echo "Linux: $(LINUX_DIR)/app e $(LINUX_DIR)/monstro-de-dados-2-linux-x64.zip"

linux-qa:
	rm -rf $(LINUX_DIR)/qa
	$(DOTNET) publish src/Game.Desktop/Game.Desktop.csproj -c Release -r linux-x64 --self-contained true -o $(LINUX_DIR)/qa/app --nologo -v q $(PUBLISH_VERSION) -p:DesktopQa=true
	python3 tools/package.py $(LINUX_DIR)/qa/app $(LINUX_DIR)/monstro-de-dados-2-linux-x64-qa.zip linux
	@echo "Linux QA: $(LINUX_DIR)/qa/app e $(LINUX_DIR)/monstro-de-dados-2-linux-x64-qa.zip"

switch:
	SWITCH_BUILD_DIR="$(SWITCH_BUILD_DIR)" JOBS="$(JOBS)" tools/switch/build.sh
	mkdir -p $(SWITCH_DIR)
	cp "$(SWITCH_BUILD_DIR)/out/nro/monstro-de-dados-2.nro" "$(SWITCH_DIR)/monstro-de-dados-2.nro"
	@if [ -f "$(SWITCH_BUILD_DIR)/out/diag/monstro-de-dados-2-diag.nro" ]; then cp "$(SWITCH_BUILD_DIR)/out/diag/monstro-de-dados-2-diag.nro" "$(SWITCH_DIR)/monstro-de-dados-2-diag.nro"; fi
	@echo "Switch: $(SWITCH_DIR)/monstro-de-dados-2.nro"

switch-qa:
	SWITCH_BUILD_DIR="$(SWITCH_BUILD_DIR)" JOBS="$(JOBS)" SWITCH_QA=1 tools/switch/build.sh
	mkdir -p $(SWITCH_DIR)
	cp "$(SWITCH_BUILD_DIR)/out/qa/monstro-de-dados-2-qa.nro" "$(SWITCH_DIR)/monstro-de-dados-2-qa.nro"
	@echo "Switch QA: $(SWITCH_DIR)/monstro-de-dados-2-qa.nro"

test:
	tools/test.sh

balance:
	$(DOTNET) run -c Release --project tools/Balance -- run tools/Balance/scenarios/$(SCENARIO).json artifacts/balance/$(SCENARIO).csv

balance-report:
	$(DOTNET) run -c Release --project tools/Balance -- report artifacts/balance/$(SCENARIO).csv artifacts/balance/$(SCENARIO).html

clean:
	rm -rf $(WEB_DIR) $(WIN_DIR) $(LINUX_DIR)
