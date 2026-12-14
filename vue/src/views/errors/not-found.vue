<script setup lang="ts">
import { t } from '../../api';
</script>

<template>
    <section class="not-found-page">
        <div class="not-found-card">
            <div class="visual" aria-hidden="true">
                <div class="visual-orbit orbit-one"></div>
                <div class="visual-orbit orbit-two"></div>
                <div class="visual-core">
                    <span class="digit">4</span>
                    <span class="zero">
                        <span class="zero-inner"></span>
                    </span>
                    <span class="digit">4</span>
                </div>
                <span class="float-dot dot-one"></span>
                <span class="float-dot dot-two"></span>
                <span class="float-dot dot-three"></span>
                <span class="float-cross cross-one">+</span>
                <span class="float-cross cross-two">+</span>
            </div>

            <div class="message">
                <span class="eyebrow"><span class="eyebrow-line"></span> ERROR 404</span>
                <h1>{{ t('PageNotFound', '找不到页面') }}</h1>
                <p>{{ t('PageNotFoundDescription', '抱歉，您访问的页面不存在、已被移动，或暂时无法访问。') }}</p>
            </div>

            <div class="actions">
                <router-link class="home-button" :to="{ name: 'app' }">
                    <i class="fa-solid fa-house" aria-hidden="true"></i>
                    {{ t('Workbench', '返回工作台') }}
                    <i class="fa-solid fa-arrow-right button-arrow" aria-hidden="true"></i>
                </router-link>
            </div>

            <div class="card-footer">
                <span class="footer-mark"><i class="fa-solid fa-industry" aria-hidden="true"></i></span>
                <span>CustomerBot</span>
                <span class="footer-separator"></span>
                <span>PAGE NOT FOUND</span>
            </div>
        </div>
    </section>
</template>

<style scoped>
.not-found-page {
    display: grid;
    place-items: center;
    min-height: min(680px, calc(100dvh - 150px));
    padding: clamp(12px, 3vw, 32px);
}

.not-found-card {
    --illustration-shadow: color-mix(in srgb, var(--app-accent) 12%, transparent);
    position: relative;
    display: flex;
    flex-direction: column;
    align-items: center;
    width: min(100%, 760px);
    min-height: 510px;
    overflow: hidden;
    padding: 34px 32px 0;
    border: 1px solid var(--app-border);
    border-radius: 20px;
    background:
        radial-gradient(ellipse at 50% 26%, var(--el-color-primary-light-9) 0%, transparent 68%),
        linear-gradient(145deg, var(--app-surface) 0%, var(--app-canvas) 100%);
    box-shadow: 0 12px 40px #183b6510, 0 2px 8px #183b6508;
}

.visual {
    position: relative;
    display: grid;
    place-items: center;
    width: 260px;
    height: 225px;
    flex: none;
}

.visual-orbit {
    position: absolute;
    border: 1px solid var(--el-color-primary-light-7);
    border-radius: 50%;
}

.orbit-one {
    width: 205px;
    height: 205px;
    border-style: dashed;
    opacity: 0.65;
}

.orbit-two {
    width: 164px;
    height: 164px;
    border-color: var(--el-color-primary-light-8);
}

.visual-core {
    position: relative;
    z-index: 1;
    display: flex;
    align-items: center;
    gap: 7px;
    color: color-mix(in srgb, var(--app-accent) 65%, var(--app-text));
    font-size: 86px;
    font-weight: 750;
    line-height: 1;
    letter-spacing: -7px;
    text-shadow: 0 5px 18px var(--illustration-shadow);
}

.digit {
    position: relative;
    top: -2px;
}

.zero {
    display: grid;
    width: 67px;
    height: 91px;
    place-items: center;
    border: 10px solid var(--app-accent);
    border-radius: 50%;
    background: linear-gradient(145deg, var(--app-surface), var(--el-color-primary-light-8));
    box-shadow: inset 0 2px 8px var(--illustration-shadow), 0 6px 16px var(--illustration-shadow);
}

.zero-inner {
    width: 13px;
    height: 13px;
    border-radius: 50%;
    background: var(--el-color-primary-light-5);
}

.float-dot {
    position: absolute;
    border-radius: 50%;
    background: var(--el-color-primary-light-3);
    box-shadow: 0 0 0 5px var(--illustration-shadow);
}

.dot-one {
    top: 39px;
    right: 43px;
    width: 7px;
    height: 7px;
}

.dot-two {
    bottom: 36px;
    left: 35px;
    width: 5px;
    height: 5px;
}

.dot-three {
    top: 74px;
    left: 25px;
    width: 4px;
    height: 4px;
    background: var(--el-color-primary-light-5);
}

.float-cross {
    position: absolute;
    color: var(--el-color-primary-light-5);
    font-size: 20px;
    font-weight: 300;
}

.cross-one {
    top: 29px;
    left: 69px;
}

.cross-two {
    right: 35px;
    bottom: 49px;
    font-size: 15px;
}

.message {
    max-width: 500px;
    text-align: center;
}

.eyebrow {
    display: inline-flex;
    align-items: center;
    gap: 9px;
    color: var(--app-muted);
    font-size: 11px;
    font-weight: 700;
    letter-spacing: 2.4px;
}

.eyebrow-line {
    width: 20px;
    height: 2px;
    border-radius: 2px;
    background: var(--app-accent);
}

.message h1 {
    margin: 12px 0 9px;
    color: var(--app-text);
    font-size: clamp(23px, 3vw, 28px);
    font-weight: 650;
    line-height: 1.4;
    letter-spacing: 0.5px;
}

.message p {
    margin: 0;
    color: var(--app-muted);
    font-size: 14px;
    line-height: 1.8;
}

.actions {
    display: flex;
    justify-content: center;
    margin-top: 25px;
}

.home-button {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    gap: 10px;
    min-width: 174px;
    height: 44px;
    padding: 0 17px;
    border: 1px solid var(--app-accent);
    border-radius: 8px;
    background: linear-gradient(135deg, var(--app-accent), var(--el-color-primary-dark-2));
    box-shadow: 0 4px 12px var(--illustration-shadow);
    color: var(--app-on-accent);
    font-size: 14px;
    font-weight: 550;
    text-decoration: none;
    transition: transform 160ms ease, box-shadow 160ms ease, background 160ms ease;
}

.home-button:hover {
    transform: translateY(-2px);
    background: var(--app-accent);
    box-shadow: 0 7px 18px var(--illustration-shadow);
    color: var(--app-on-accent);
    text-decoration: none;
}

.button-arrow {
    margin-inline-start: 4px;
    font-size: 11px;
    opacity: 0.85;
    transition: transform 160ms ease;
}

.home-button:hover .button-arrow {
    transform: translateX(3px);
}

.card-footer {
    display: flex;
    align-items: center;
    justify-content: center;
    gap: 9px;
    width: calc(100% + 64px);
    min-height: 48px;
    margin-top: auto;
    border-top: 1px solid var(--app-border);
    color: var(--app-muted);
    font-size: 10px;
    font-weight: 600;
    letter-spacing: 1.1px;
}

.footer-mark {
    display: grid;
    width: 19px;
    height: 19px;
    place-items: center;
    border-radius: 5px;
    background: var(--el-color-primary-light-9);
    color: var(--app-accent);
    font-size: 10px;
}

.footer-separator {
    width: 3px;
    height: 3px;
    border-radius: 50%;
    background: var(--app-border);
}

@media (max-width: 700px) {
    .not-found-page {
        min-height: calc(100dvh - 120px);
        padding: 8px 0;
    }

    .not-found-card {
        min-height: 460px;
        padding: 24px 18px 0;
        border-radius: 14px;
    }

    .visual {
        transform: scale(0.88);
        margin-block: -8px;
    }

    .message p {
        max-width: 32ch;
    }

    .card-footer {
        width: calc(100% + 36px);
    }
}

@media (prefers-reduced-motion: reduce) {
    .home-button,
    .button-arrow {
        transition: none;
    }
}
</style>
