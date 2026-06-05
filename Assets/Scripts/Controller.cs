using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class RoboDogController : MonoBehaviour
{
    [Header("Body")]
    public float bodyHeight = 0.5f;          // Желаемая высота тела
    public float walkSpeed = 1.5f;           // Целевая скорость ходьбы
    public float stepDistance = 0.35f;        // Длина шага

    [Header("Legs")]
    public Transform[] legTargets;            // Цели для IK (4: FL, FR, BL, BR)
    public Transform[] legHips;               // Суставы бёдер (4)
    public Transform[] legKnees;              // Суставы коленей (4)
    public LayerMask groundLayer = ~0;        // Слой земли
    
    [Header("Step timing")]
    public float stepDuration = 0.25f;        // Длительность шага
    public float stepHeight = 0.1f;           // Высота подъёма ноги
    public float stanceRatio = 0.5f;          // Доля времени в опорной фазе

    private Rigidbody rb;
    private bool[] isMoving;                  // Флаг: шагает ли нога
    private Vector3[] footPositions;          // Текущие позиции стоп
    private Vector3[] stepStartPositions;     // Стартовые точки шага
    private Vector3[] stepTargetPositions;    // Целевые точки шага
    private float[] stepTimers;               // Таймеры шага
    private Vector3[] footNormals;            // Нормали поверхности
    private bool[] wasGrounded;               // Флаг для состояния касания

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        
        isMoving = new bool[4];
        footPositions = new Vector3[4];
        stepStartPositions = new Vector3[4];
        stepTargetPositions = new Vector3[4];
        stepTimers = new float[4];
        footNormals = new Vector3[4];
        wasGrounded = new bool[4];
        
        // Начальное позиционирование стоп
        for (int i = 0; i < 4; i++)
        {
            RaycastHit hit;
            if (Physics.Raycast(legTargets[i].position + Vector3.up * 0.2f, Vector3.down, out hit, 1f, groundLayer))
            {
                footPositions[i] = hit.point;
                footNormals[i] = hit.normal;
            }
            else
                footPositions[i] = legTargets[i].position;
            
            legTargets[i].position = footPositions[i];
            isMoving[i] = false;
        }
        
        // Назначение начальных фаз для диагональной походки: 
        // ноги 0 и 3 (FL & BR) стартуют вместе
        // ноги 1 и 2 (FR & BL) - со сдвигом
        stepTimers[0] = stepDuration * 0.75f;
        stepTimers[1] = stepDuration * 0.25f;
        stepTimers[2] = stepDuration * 0.25f;
        stepTimers[3] = stepDuration * 0.75f;
    }

    void FixedUpdate()
    {
        // 1. Определяем вектор направления движения
        Vector3 moveDirection = transform.forward;
        
        // 2. Обновляем позиции стоп на основе касания земли
        for (int i = 0; i < 4; i++)
        {
            // Если нога не шагает, проверяем касание земли
            if (!isMoving[i])
            {
                RaycastHit hit;
                Vector3 rayStart = legTargets[i].position + Vector3.up * 0.2f;
                if (Physics.Raycast(rayStart, Vector3.down, out hit, 0.5f, groundLayer))
                {
                    // Приземлились - фиксируем позицию
                    if (!wasGrounded[i])
                    {
                        footPositions[i] = hit.point;
                        footNormals[i] = hit.normal;
                        wasGrounded[i] = true;
                    }
                    else
                    {
                        // Скользим по земле вместе с роботом
                        Vector3 velocityGround = rb.velocity;
                        velocityGround.y = 0f;
                        footPositions[i] += velocityGround * Time.fixedDeltaTime * 0.95f;
                    }
                    legTargets[i].position = footPositions[i];
                }
                else
                {
                    wasGrounded[i] = false;
                    // Если нога в воздухе, просто оставляем на месте
                }
            }
        }
        
        // 3. Определяем, когда начинать шаг
        float bodySpeed = rb.velocity.magnitude;
        float speedFactor = Mathf.Clamp01(bodySpeed / walkSpeed);
        float stepInterval = stepDuration / Mathf.Max(0.1f, speedFactor);
        
        // Пары диагональных ног: [0]FL & [3]BR, [1]FR & [2]BL
        bool[] pairShouldStep = new bool[2];
        pairShouldStep[0] = (!isMoving[0] && !isMoving[3]) && (stepTimers[0] <= 0f || stepTimers[3] <= 0f);
        pairShouldStep[1] = (!isMoving[1] && !isMoving[2]) && (stepTimers[1] <= 0f || stepTimers[2] <= 0f);
        
        for (int i = 0; i < 4; i++)
        {
            // Обновляем таймеры
            if (stepTimers[i] > 0)
                stepTimers[i] -= Time.fixedDeltaTime;
            
            // Решаем, начинать ли шаг
            bool shouldStep = false;
            if (i == 0 || i == 3) shouldStep = pairShouldStep[0];
            else shouldStep = pairShouldStep[1];
            
            if (shouldStep && !isMoving[i])
            {
                StartStep(i, moveDirection);
            }
        }
        
        // 4. Анимируем шаги
        for (int i = 0; i < 4; i++)
        {
            if (isMoving[i])
            {
                float t = 1f - (stepTimers[i] / stepDuration);
                Vector3 newPos = Vector3.Lerp(stepStartPositions[i], stepTargetPositions[i], t);
                // Добавляем дугу (подъём ноги)
                float arc = Mathf.Sin(t * Mathf.PI) * stepHeight;
                newPos.y += arc;
                legTargets[i].position = newPos;
                
                if (t >= 1f)
                {
                    // Шаг завершён
                    isMoving[i] = false;
                    footPositions[i] = stepTargetPositions[i];
                    legTargets[i].position = footPositions[i];
                    wasGrounded[i] = true;
                    
                    // Сброс таймера для следующего шага
                    stepTimers[i] = stepInterval * stanceRatio;
                }
            }
        }
        
        // 5. Управление положением тела (удержание высоты)
        RaycastHit bodyHit;
        if (Physics.Raycast(transform.position, Vector3.down, out bodyHit, bodyHeight + 0.5f, groundLayer))
        {
            float currentHeight = transform.position.y - bodyHit.point.y;
            float heightError = bodyHeight - currentHeight;
            Vector3 force = Vector3.up * heightError * rb.mass * 20f;
            rb.AddForce(force, ForceMode.Force);
        }
        
        // 6. Поддержание скорости ходьбы
        Vector3 currentVel = rb.velocity;
        Vector3 targetVel = moveDirection * walkSpeed;
        Vector3 velError = targetVel - currentVel;
        Vector3 walkForce = velError * rb.mass * 5f;
        walkForce.y = 0f;
        rb.AddForce(walkForce, ForceMode.Force);
        
        // Небольшое демпфирование вращения для устойчивости
        rb.AddTorque(-rb.angularVelocity * 2f, ForceMode.Acceleration);
    }
    
    void StartStep(int legIndex, Vector3 walkDir)
    {
        isMoving[legIndex] = true;
        stepStartPositions[legIndex] = legTargets[legIndex].position;
        
        // Вычисляем целевую позицию шага
        Vector3 targetOffset = walkDir * stepDistance;
        
        // Для задних ног шаг немного короче
        if (legIndex >= 2) targetOffset *= 0.9f;
        
        stepTargetPositions[legIndex] = footPositions[legIndex] + targetOffset;
        stepTimers[legIndex] = stepDuration;
        wasGrounded[legIndex] = false;
    }
    
    // Отрисовка вспомогательных линий в редакторе
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        if (legTargets != null)
        {
            foreach (var t in legTargets)
                if (t) Gizmos.DrawSphere(t.position, 0.03f);
        }
        
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(transform.position, transform.position + transform.forward * walkSpeed);
    }
}