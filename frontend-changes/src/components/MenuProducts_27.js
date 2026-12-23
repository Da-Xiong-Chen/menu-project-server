import React from 'react';
import { useGlobalContext_xx } from '../pages/order/Context_27';
import showPlaceholder from './showPlaceholder';

const MenuProducts_27 = ({ products }) => {
  const { cart, increase, decrease } = useGlobalContext_xx();

  return (
    <ul className='menu-grid'>
      {products.map(({ id, title, chinese, descrip, price, img }) => {
        const name = chinese || title;
        // 購物車的編號是文字，後端的編號是數字
        const amount = cart.find((item) => item.id === String(id))?.amount || 0;

        return (
          <li className='menu-card' key={id}>
            <img src={img} alt={name} loading='lazy' onError={showPlaceholder} />
            <div className='menu-card-body'>
              <h3>{name}</h3>
              {chinese && <p lang='en'>{title}</p>}
              {descrip && <p>{descrip}</p>}
              <div className='menu-card-bottom'>
                <strong>${price}</strong>
                {amount > 0 ? (
                  <div className='menu-stepper'>
                    <button type='button' aria-label={`減少${name}`} onClick={() => decrease(String(id))}>−</button>
                    <span aria-live='polite'>{amount}</span>
                    <button type='button' aria-label={`增加${name}`} onClick={() => increase(String(id))}>＋</button>
                  </div>
                ) : (
                  <button type='button' className='menu-add' aria-label={`加入${name}`} onClick={() => increase(String(id))}>加入</button>
                )}
              </div>
            </div>
          </li>
        );
      })}
    </ul>
  );
};

export default MenuProducts_27;
