;;; Regression test for TASK-0051: Layout030.lsp 1/180 scale in T-CK & T-TKI
(defun c:VERIFY_LAYOUT030_180 ( / ok fail cnt ds i_m100 i_m180 i_m200 i_175 i_180 i_200
                                 r_mm r_m p1 p2 t1 t2 ss ent_count dem2)
  (setq ok 0 fail 0)
  (defun _assert (cond_val msg)
    (if cond_val
      (progn (setq ok (1+ ok)) (princ (strcat "\n[PASS] " msg)))
      (progn (setq fail (1+ fail)) (princ (strcat "\n[FAIL] " msg)))))

  ;; 1. Verify configured scale lists
  (_assert (= (length *DT-TYLE*) 20)
           (strcat "*DT-TYLE* has 20 mm scales (got " (itoa (length *DT-TYLE*)) ")"))
  (_assert (= (length *DT-TYLE-M*) 9)
           (strcat "*DT-TYLE-M* has 9 m scales (got " (itoa (length *DT-TYLE-M*)) ")"))
  (_assert (not (null (member 180 *DT-TYLE*))) "180 present in *DT-TYLE*")
  (_assert (not (null (member 180 *DT-TYLE-M*))) "180 present in *DT-TYLE-M*")

  ;; 2. Fresh drawing: dt-thieu-block-p must be T, dt-tao-bo-block nil creates 29 blocks
  (_assert (eq (dt-thieu-block-p) T) "Fresh drawing reports missing blocks")
  (setq cnt (dt-tao-bo-block nil))
  (_assert (= cnt 29) (strcat "dt-tao-bo-block nil created 29 blocks (got " (itoa cnt) ")"))
  (_assert (null (dt-thieu-block-p)) "After full creation dt-thieu-block-p is nil")

  ;; 3. Verify block names, geometry widths, and parsing
  (_assert (not (null (tblsearch "BLOCK" "KHUNG-IN-A3-0180"))) "Block KHUNG-IN-A3-0180 exists")
  (_assert (not (null (tblsearch "BLOCK" "KHUNG-IN-A3-M0180"))) "Block KHUNG-IN-A3-M0180 exists")

  (setq r_mm (dt-rong-block "KHUNG-IN-A3-0180"))
  (setq r_m  (dt-rong-block "KHUNG-IN-A3-M0180"))
  (_assert (and r_mm (< (abs (- r_mm (* *DT-RONG* 180.0))) 0.01))
           (strcat "KHUNG-IN-A3-0180 width = 62100.0 mm (got " (if r_mm (rtos r_mm 2 2) "nil") ")"))
  (_assert (and r_m (< (abs (- r_m (* *DT-RONG* 0.18))) 0.001))
           (strcat "KHUNG-IN-A3-M0180 width = 62.10 m (got " (if r_m (rtos r_m 2 4) "nil") ")"))

  (setq p1 (dt-tach-ten "KHUNG-IN-A3-0180"))
  (setq p2 (dt-tach-ten "KHUNG-IN-A3-M0180"))
  (_assert (equal p1 '(180 . nil)) "dt-tach-ten parses KHUNG-IN-A3-0180 -> (180 . nil)")
  (_assert (equal p2 '(180 . T))   "dt-tach-ten parses KHUNG-IN-A3-M0180 -> (180 . T)")

  (setq t1 (tvxd30-tach-ten "KHUNG-IN-A3-0180"))
  (setq t2 (tvxd30-tach-ten "KHUNG-IN-A3-M0180"))
  (_assert (equal t1 '(180 . nil)) "tvxd30-tach-ten parses KHUNG-IN-A3-0180 -> (180 . nil)")
  (_assert (equal t2 '(180 . T))   "tvxd30-tach-ten parses KHUNG-IN-A3-M0180 -> (180 . T)")

  ;; 4. Verify dropdown ordering in dt-ds-tyle
  (setq ds (dt-ds-tyle))
  (setq i_m100 (vl-position '(100 . T) ds)
        i_m180 (vl-position '(180 . T) ds)
        i_m200 (vl-position '(200 . T) ds)
        i_175  (vl-position '(175 . nil) ds)
        i_180  (vl-position '(180 . nil) ds)
        i_200  (vl-position '(200 . nil) ds))
  (_assert (and i_m100 i_m180 i_m200 (< i_m100 i_m180) (< i_m180 i_m200))
           "1 : 180 (m) ordered between 1 : 100 (m) and 1 : 200 (m)")
  (_assert (and i_175 i_180 i_200 (< i_175 i_180) (< i_180 i_200))
           "1 : 180 ordered between 1 : 175 and 1 : 200")

  ;; 5. Verify inserting KHUNG-IN-A3-0180 and KHUNG-IN-A3-0100 frames
  (dt-lo-layer *DT-LAYERKHUNG*)
  (setvar "CLAYER" *DT-LAYERKHUNG*)
  (_assert (eq (dt-chen-khung "KHUNG-IN-A3-0100" '(0.0 0.0 0.0) 0.0 "OLD_FRAME" "01") T)
           "Insert existing KHUNG-IN-A3-0100 frame")
  (_assert (eq (dt-chen-khung "KHUNG-IN-A3-0180" '(100000.0 0.0 0.0) 0.0 "NEW_180" "02") T)
           "Insert new KHUNG-IN-A3-0180 frame")
  (setq ss (ssget "_X" (list '(0 . "INSERT") '(2 . "KHUNG-IN-A3-0180"))))
  (_assert (and ss (= (sslength ss) 1) (= (dt-att (ssname ss 0) "TY_LE") "180")
                (= (dt-att (ssname ss 0) "SO_TO") "02"))
           "Inserted KHUNG-IN-A3-0180 has TY_LE=180 and SO_TO=02")

  ;; 6. Simulate old drawing upgrade: remove 180 blocks, keep placed KHUNG-IN-A3-0100
  (dt-xoa-block "KHUNG-IN-A3-0180")
  (dt-xoa-block "KHUNG-IN-A3-M0180")
  (_assert (eq (dt-thieu-block-p) T) "Old drawing missing 1/180 triggers dt-thieu-block-p")
  (setq dem2 (dt-tao-bo-block nil))
  (_assert (= dem2 2) (strcat "Non-destructive sync creates only 2 missing blocks (got " (itoa dem2) ")"))
  (_assert (null (dt-thieu-block-p)) "After sync dt-thieu-block-p is nil")
  (setq ent_count (dt-dem-khung))
  (_assert (= ent_count 1) (strcat "Existing placed KHUNG-IN-A3-0100 preserved (count=" (itoa ent_count) ")"))

  (princ (strcat "\n=== TASK-0051 SUMMARY: PASS=" (itoa ok) " FAIL=" (itoa fail) " ===\n"))
  (princ))
