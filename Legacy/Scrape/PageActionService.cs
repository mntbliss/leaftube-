using System.Text.Json;
using Microsoft.UI.Xaml.Controls;

namespace leaftube.Legacy.Scrape;

// Clicks save, like, subscribe and reorder on the YouTube Music page. To be replaced by InnerTube requests.
internal sealed class PageActionService
{
    public async Task<bool> ClickPageActionAsync(WebView2 webView, string action)
    {
        var encoded = JsonSerializer.Serialize(action);
        var raw = await webView.ExecuteScriptAsync($$"""
            (() => {
              const action = {{encoded}};
              const clickMatch = (selectors) => {
                for (const selector of selectors) {
                  const node = document.querySelector(selector);
                  if (!node) continue;
                  const button = node.matches('button') ? node : (node.querySelector('button') || node);
                  button.click();
                  return true;
                }
                return false;
              };
              if (action === 'save') return clickMatch(['button[aria-label*="Save" i]', '[aria-label*="Save to library" i]', 'ytmusic-toggle-button-renderer[aria-label*="Save" i]']);
              if (action === 'like') return clickMatch(['ytmusic-responsive-header-renderer button[aria-label*="Like" i]', 'ytmusic-detail-header-renderer button[aria-label*="Like" i]', 'button[aria-label="Like"]']);
              if (action === 'subscribe') return clickMatch(['button[aria-label*="Subscribe" i]', 'ytmusic-subscribe-button-renderer button', '#subscribe-button button']);
              return false;
            })()
            """);
        return string.Equals(raw?.Trim('"'), "true", StringComparison.OrdinalIgnoreCase);
    }

    public async Task<bool> MovePlaylistItemAsync(WebView2 webView, int fromIndex, int toIndex)
    {
        var raw = await webView.ExecuteScriptAsync($$"""
            (async () => {
              const fromIndex = {{fromIndex}};
              const toIndex = {{toIndex}};
              const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));
              const shelf = document.querySelector('ytmusic-playlist-shelf-renderer, ytmusic-shelf-renderer');
              if (!shelf) return false;
              const items = () => Array.from(shelf.querySelectorAll('ytmusic-responsive-list-item-renderer'));
              const list = items();
              const fromItem = list[fromIndex];
              const toItem = list[toIndex];
              if (!fromItem || !toItem) return false;

              try {
                const dataTransfer = new DataTransfer();
                fromItem.dispatchEvent(new DragEvent('dragstart', { bubbles: true, cancelable: true, dataTransfer }));
                toItem.dispatchEvent(new DragEvent('dragenter', { bubbles: true, cancelable: true, dataTransfer }));
                toItem.dispatchEvent(new DragEvent('dragover', { bubbles: true, cancelable: true, dataTransfer }));
                toItem.dispatchEvent(new DragEvent('drop', { bubbles: true, cancelable: true, dataTransfer }));
                fromItem.dispatchEvent(new DragEvent('dragend', { bubbles: true, cancelable: true, dataTransfer }));
                await sleep(180);
              } catch {}

              const moved = items();
              if (moved[toIndex] === fromItem || moved.indexOf(fromItem) === toIndex) return true;

              const step = toIndex > fromIndex ? 1 : -1;
              const label = step > 0 ? 'move down' : 'move up';
              for (let index = fromIndex; index !== toIndex; index += step) {
                const currentItems = items();
                const item = currentItems[index];
                if (!item) return false;
                const menuButton = item.querySelector('ytmusic-menu-renderer button, button[aria-label*="Action" i], button[aria-label*="menu" i]');
                if (!menuButton) return false;
                menuButton.click();
                await sleep(160);
                const entry = Array.from(document.querySelectorAll('ytmusic-menu-popup-renderer ytmusic-menu-navigation-item-renderer, ytmusic-menu-service-item-renderer, tp-yt-paper-item, yt-list-item-view-model'))
                  .find((node) => (node.textContent || '').toLowerCase().includes(label));
                if (!entry) return false;
                entry.click();
                await sleep(180);
              }
              return true;
            })()
            """);
        return string.Equals(raw?.Trim('"'), "true", StringComparison.OrdinalIgnoreCase);
    }
}
