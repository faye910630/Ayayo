@echo off
cd /d "%~dp0"
python bake_sprites.py
python ayayo_pet.py
pause
