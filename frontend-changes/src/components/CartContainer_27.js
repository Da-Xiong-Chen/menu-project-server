import React, { useState, useEffect } from 'react';
import CartItem from './CartItem_27';
import CartItem2 from './CartItem_Finish';
import { Link } from 'react-router-dom';
import { useLocation } from 'react-router-dom';

// import data from '../data';

import { useGlobalContext_xx } from '../pages/order/Context_27';
import '../pages/order/cart-bar.css';

const CartContainer = () => {

  // 從菜單頁過來時，回到頁面最上方
  useEffect(() => { window.scrollTo(0, 0); }, []);

  const location = useLocation();
  const searchParams = new URLSearchParams(location.search);
    const inputValue = searchParams.get('inputValue');

  // const [cart, setCart] = useState(data);
  // const [total, setTotal] = useState(0);
  // const [amount, setAmount] = useState(0);
  const {cart, total, amount, order, submitting, error, submitOrder } = useGlobalContext_xx();

  // 後端建立訂單後，顯示訂單編號與後端算出的金額
  if (order) {
    return (
      <section className='cart'>
        <header>
          <div className='cart2'>
            <h2>點餐成功</h2>
            <h3>訂單編號 {order.id}</h3>
            <h3>{order.tableNumber}桌點選的項目</h3>
            <h3>今日消費金額為 <span>${order.total}</span></h3>
            {order.discount > 0 && <h4>已為您折價 {order.discount} 元</h4>}
            <h3 className='empty-cart'>餐點已通知店家，請至櫃台結帳</h3>
          </div>
        </header>
        <div className='cart1'>
          {cart.map((item) => {
            return <CartItem2 key={item.id} {...item} />;
          })}
        </div>
        <footer>
          <div className='cart-total'>
            <h4>
              原始金額: <span>${order.originalTotal}</span>
            </h4>
          </div>
          <button className='custom-btn btn-3'><span><a href='/' className='word'>再點一次</a></span></button>
        </footer>
      </section>
    );
  }

  return (
    <section className='cart'>
      {/* cart header */}
      <header>
      <h2>
      <Link to={`/choose_page_27?inputValue=${encodeURIComponent(inputValue)}`} class="submit"><button className='button1019'>回選單頁面</button></Link>
      <Link to={`/supa_menu_27?inputValue=${encodeURIComponent(inputValue)}`} class="submit">  <button className='button10191'>回菜單介紹</button></Link>
      </h2>
      <h2></h2>
        <h2>今日提供的餐點</h2>

      </header>
      {/* cart items */}
      <div className='cart1'>
        {cart.map((item) => {
          return <CartItem key={item.id} {...item} />;
        })}
      </div>
      {/* cart footer */}
      <footer className='cart-bar'>
        <hr />
        <div className='cart-total2'>
          <h4>
            <span>total <span className='cart-count'>（{amount} 份）</span></span> <span>${total}</span>
          </h4>
        </div>
        {error && <h4 role='alert' className='cart-error'>{error}</h4>}
        <button className='btn clear-btn' disabled={submitting} onClick={() => submitOrder(inputValue)}>
          {submitting ? '送出中…' : '送出'}
        </button>
      </footer>
    </section>
  );
};

export default CartContainer;
