APP := Usage HUD.app

.PHONY: app
app:
	mkdir -p "$(APP)/Contents/MacOS"
	swiftc -parse-as-library -O -sdk "$$(xcrun --show-sdk-path)" \
		-o "$(APP)/Contents/MacOS/UsageHUD" \
		Sources/UsageHUD/*.swift \
		-framework AppKit -framework SwiftUI
	cp Info.plist "$(APP)/Contents/Info.plist"
