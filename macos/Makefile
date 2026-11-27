APP ?= Usage HUD.app
TARGET ?=

.PHONY: app
app:
	mkdir -p "$(APP)/Contents/MacOS"
	swiftc -parse-as-library -O -sdk "$$(xcrun --show-sdk-path)" \
		$(if $(TARGET),-target $(TARGET),) \
		-o "$(APP)/Contents/MacOS/UsageHUD" \
		Sources/UsageHUD/*.swift \
		-framework AppKit -framework SwiftUI
	cp Info.plist "$(APP)/Contents/Info.plist"
