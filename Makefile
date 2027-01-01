# Build shortcuts. Run `make` or `make help` to see the targets.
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
	@echo "Targets:"
	@echo "  make web      - web game in $(WEB_DIR)/app and zip $(WEB_DIR)/monstro-de-dados-2-web.zip"
	@echo "  make web-qa   - web game in QA mode (every map open, Debug and Ajustes) in the same folder $(WEB_DIR)/app"
	@echo "  make windows  - Windows x64 game in $(WIN_DIR)/app and zip $(WIN_DIR)/monstro-de-dados-2-windows-x64.zip"
	@echo "  make windows-qa - QA Windows x64 game (every map open) in $(WIN_DIR)/qa/app and zip $(WIN_DIR)/monstro-de-dados-2-windows-x64-qa.zip"
	@echo "  make linux    - Linux x64 game in $(LINUX_DIR)/app and zip $(LINUX_DIR)/monstro-de-dados-2-linux-x64.zip"
	@echo "  make linux-qa - QA Linux x64 game (every map open) in $(LINUX_DIR)/qa/app and zip $(LINUX_DIR)/monstro-de-dados-2-linux-x64-qa.zip"
	@echo "  make switch   - Switch .nro in $(SWITCH_DIR)/monstro-de-dados-2.nro (uses $(SWITCH_BUILD_DIR))"
	@echo "  make switch-qa - Switch QA .nro (every map open, Debug and Ajustes) in $(SWITCH_DIR)/monstro-de-dados-2-qa.nro"
	@echo "  make all      - the four builds"
	@echo "  make test     - every test (tools/test.sh)"
	@echo "  make balance SCENARIO=<name> - balance lab: runs tools/Balance/scenarios/<name>.json and writes artifacts/balance/<name>.csv"
	@echo "  make balance-report SCENARIO=<name> - makes artifacts/balance/<name>.html from the CSV"
	@echo "  make preset-list - catalogue of custom starts in presets/*.mk"
	@echo "  make preset-web PRESET=<name> - web build of the preset in $(PREVIEW_DIR); use the skill inicio-personalizado"
	@echo "  make preset-web QUERY=<query> PRESET_NAME=<name> - build of a preset without saving it in the catalogue"
	@echo "  make clean    - deletes the folders and zips of web/windows/linux in $(ARTIFACTS)"
	@echo "Variables: ARTIFACTS, SWITCH_BUILD_DIR, JOBS, DOTNET, PRESET, QUERY"

preset-list:
	@echo "Presets (use PRESET=<name>):"
	@for f in presets/*.mk; do \
		n=$$(basename $$f .mk); \
		name=$$(sed -n 's/^PRESET_NAME *:= *//p' $$f | head -1); \
		desc=$$(sed -n 's/^PRESET_DESC *:= *//p' $$f | head -1); \
		query=$$(sed -n 's/^PRESET_QUERY *:= *//p' $$f | head -1); \
		echo "  $$n - $$name"; \
		echo "      $$desc"; \
		echo "      query: ?teste=$$query"; \
	done

preset-web:
	@test -n "$(strip $(QUERY))" || (echo "Choose PRESET=<name> (see make preset-list) or pass QUERY=time,weapons,level,improvements,level"; exit 1)
	$(MAKE) web
	rm -rf $(PREVIEW_DIR)
	mkdir -p $(PREVIEW_DIR)
	cp -a $(WEB_DIR)/app/. $(PREVIEW_DIR)/
	@echo "Preset: $(if $(PRESET_NAME),$(PRESET_NAME),Personalizado)"
	@echo "Description: $(PRESET_DESC)"
	@echo "Folder: $(PREVIEW_DIR)"
	@echo "Query: ?teste=$(QUERY)"

web:
	$(DOTNET) publish src/Game.Web -c Release --nologo $(PUBLISH_VERSION)
	rm -rf $(WEB_DIR)
	mkdir -p $(WEB_DIR)/app
	cp -a src/Game.Web/bin/Release/net10.0/browser-wasm/AppBundle/. $(WEB_DIR)/app/
	sed -i 's|<body>|<body data-version="$(BUILD_VERSION)">|' $(WEB_DIR)/app/index.html
	python3 tools/package.py $(WEB_DIR)/app $(WEB_DIR)/monstro-de-dados-2-web.zip web
	@echo "Web: $(WEB_DIR)/app and $(WEB_DIR)/monstro-de-dados-2-web.zip"

web-qa: web
	@qa_ver=$$(printf '%s\n' "$(BUILD_VERSION)" | sed -E 's/^(v[0-9]+\.[0-9]+\.[0-9]+)-/\1-qa-/'); \
	sed -i "s|<title>|<title>QA - |; s|<body data-version=\"[^\"]*\">|<body data-channel=\"qa\" data-version=\"$$qa_ver\">|" $(WEB_DIR)/app/index.html; \
	grep -q 'data-channel="qa"' $(WEB_DIR)/app/index.html || (echo "error: index.html has no data-channel qa" >&2; exit 1); \
	python3 tools/package.py $(WEB_DIR)/app $(WEB_DIR)/monstro-de-dados-2-web.zip web
	@echo "Web QA: $(WEB_DIR)/app (data-channel=qa)"

windows:
	rm -rf $(WIN_DIR)
	$(DOTNET) publish src/Game.Desktop/Game.Desktop.csproj -c Release -r win-x64 --self-contained true -o $(WIN_DIR)/app --nologo -v q $(PUBLISH_VERSION)
	python3 tools/package.py $(WIN_DIR)/app $(WIN_DIR)/monstro-de-dados-2-windows-x64.zip windows
	@echo "Windows: $(WIN_DIR)/app and $(WIN_DIR)/monstro-de-dados-2-windows-x64.zip"

windows-qa:
	rm -rf $(WIN_DIR)/qa
	$(DOTNET) publish src/Game.Desktop/Game.Desktop.csproj -c Release -r win-x64 --self-contained true -o $(WIN_DIR)/qa/app --nologo -v q $(PUBLISH_VERSION) -p:DesktopQa=true
	python3 tools/package.py $(WIN_DIR)/qa/app $(WIN_DIR)/monstro-de-dados-2-windows-x64-qa.zip windows
	@echo "Windows QA: $(WIN_DIR)/qa/app and $(WIN_DIR)/monstro-de-dados-2-windows-x64-qa.zip"

linux:
	rm -rf $(LINUX_DIR)
	$(DOTNET) publish src/Game.Desktop/Game.Desktop.csproj -c Release -r linux-x64 --self-contained true -o $(LINUX_DIR)/app --nologo -v q $(PUBLISH_VERSION)
	python3 tools/package.py $(LINUX_DIR)/app $(LINUX_DIR)/monstro-de-dados-2-linux-x64.zip linux
	@echo "Linux: $(LINUX_DIR)/app and $(LINUX_DIR)/monstro-de-dados-2-linux-x64.zip"

linux-qa:
	rm -rf $(LINUX_DIR)/qa
	$(DOTNET) publish src/Game.Desktop/Game.Desktop.csproj -c Release -r linux-x64 --self-contained true -o $(LINUX_DIR)/qa/app --nologo -v q $(PUBLISH_VERSION) -p:DesktopQa=true
	python3 tools/package.py $(LINUX_DIR)/qa/app $(LINUX_DIR)/monstro-de-dados-2-linux-x64-qa.zip linux
	@echo "Linux QA: $(LINUX_DIR)/qa/app and $(LINUX_DIR)/monstro-de-dados-2-linux-x64-qa.zip"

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
