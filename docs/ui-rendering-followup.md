# UI rendering follow-up

Keep existing independent background, foreground and drag canvases. Avoid forcing foreground redraws for pending achievement toasts on pages that cannot display them; resume toast processing on eligible pages. Reuse wordmark offset arrays, avoid redundant footer transform writes, and evaluate LayerPop game-over once per draw. No graphics settings or visual redesign. Full board/animation canvas separation deferred until Unity visual and input regression testing is available.
