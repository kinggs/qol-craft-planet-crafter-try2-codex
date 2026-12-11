DOTNET ?= $(if $(wildcard $(HOME)/.local/share/mise/dotnet-root/dotnet),$(HOME)/.local/share/mise/dotnet-root/dotnet,dotnet)
ifneq ($(dir $(DOTNET)),./)
export PATH := $(dir $(DOTNET)):$(PATH)
export DOTNET_ROOT := $(patsubst %/,%,$(dir $(abspath $(DOTNET))))
endif
export DOTNET_CLI_HOME := /tmp/qol-craft-try2-codex-cli
export NUGET_PACKAGES ?= $(HOME)/.nuget/packages
export DOTNET_NOLOGO := 1
export DOTNET_CLI_TELEMETRY_OPTOUT := 1
version := $(word 1,$(shell cat version.txt))
label := $(word 2,$(shell cat version.txt))
stamp := $(version)+b$(shell git rev-list --count HEAD 2>/dev/null || echo 0).$(shell git rev-parse --short HEAD 2>/dev/null || echo local)
flags := -c Release -p:DisplayVersion=$(stamp)
.PHONY: help verify-and-fix verify build test restore
help:
	@echo 'make verify-and-fix | verify | test | build'
restore:
	@$(DOTNET) restore tests/Tests.csproj
	@$(DOTNET) restore src/QolCraft.csproj
verify-and-fix: restore
	@$(DOTNET) format whitespace tests/Tests.csproj --no-restore
	@$(DOTNET) format whitespace src/QolCraft.csproj --no-restore
	@$(MAKE) --no-print-directory test build
build:
	$(DOTNET) build src/QolCraft.csproj $(flags) -warnaserror
test:
	$(DOTNET) test tests/Tests.csproj -c Release
verify: restore
	$(DOTNET) format whitespace src/QolCraft.csproj --no-restore --verify-no-changes
	$(DOTNET) format whitespace tests/Tests.csproj --no-restore --verify-no-changes
	$(MAKE) --no-print-directory test build
	python3 scripts/package.py "$(label)" "$(stamp)"
