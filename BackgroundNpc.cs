using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.AI;

public class BackgroundNpc : MonoBehaviour
{
    /**Background Npc:
     * This class acts as the behavior for the background NPCs
     * walking around in the powwow grounds. It controls
     * which action they are doing and how it is done.
     *                                  - Sky
     * 
     * PS* blipping is the action where the main NPCS navmesh behavior
     * needs to be prioritized so the NPC stops navmesh tracking.
     */

    private NavMeshAgent agent;
    private Animator animator;
    public float animationSpeedMultiplier = 0.25f;
    [HideInInspector] public Transform npcTalkingTo = null;
    //amount of time an npc talks to another
    public int npcTalkTime = 60;
    private int npcTalkingToTimer = 0;

    //amount of time before that npc can talk again in seconds
    public int TalkBreakTime = 30;
    private int inbetweenTalkingTimer = 0;

    //which state it was at before it starting talking
    private BrainStates StateBeforeTalking;

    [Tooltip("The distance where if an npc happens to lock onto an npc " +
        "without stopping it will break the connection past this distance.")]
    public float maxTalkingDistance = 0.2f;

    public float ConstantTalkingDistance = 3;

    //[HideInInspector]
    public Transform LocationToStare;
    public int timeToStare = 40;
    private int stareTimer = 0;
    public float maxStareDistance = 40;
    public float inbetweenStaringTime = 120;
    private float inbetweenStaringTimer = 0;
    [HideInInspector] public bool IsOnStairs = false;

    [SerializeField]public bool IsRunningAnimation;

    //states of what its possible to be doing
    public enum BrainStates{
        WANDERING,
        STANDING,
        TALKING,
        STAREATPOWWOW,
        SITTING,
        DRUMMING,
        SINGING,
        NONE,
    }

    public Transform wanderRegion;
    public BrainStates brainState;
    private BrainStates previousBrainState = BrainStates.NONE;

    [Tooltip("The amount of time in SECONDS, before changing destination, while Wandering")]
    public int ChangeDestMax = 5;
    public int ChangeDestMin = 1;
    private int currentWanderSwitch = 0;
    private int destinationTimer = 0;
    private Vector3 RandomWanderPos;
    private Vector3 prevRandomWanderPos;

    private bool isReabling = false;

    // Start is called before the first frame update
    void Start()
    {
        
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponent<Animator>();
        
        //this way the npc can stand off navmesh surface
        if (brainState == BrainStates.STANDING)
        {
            agent.enabled = false;
        }

        

        //randomly set the amount of time before an npc can talk
        inbetweenTalkingTimer = Random.Range(0, TalkBreakTime) * 60;
        inbetweenStaringTimer = Random.Range(0, inbetweenStaringTime) * 60;

        //npc prefabs cannot have a reference to their intial wander region
        //find it anyway if its just a prefab
        if (wanderRegion == null)
        {
            wanderRegion = GameObject.Find("ParkingLot").transform;
        }
    }
    private void FixedUpdate()
    {
        //each period for the switch choose a new
        //destination and random time
        destinationTimer++;
        if (brainState != BrainStates.STANDING)
        {
            if (destinationTimer >= currentWanderSwitch)
            {
                chooseNewWanderTarget();
            }
        }
        
        //needs to be here because fixedUpdate
        if (brainState == BrainStates.TALKING)
        {
            npcTalkingToTimer++;
        } else
        {
            inbetweenTalkingTimer++;
        }

        if (brainState == BrainStates.STAREATPOWWOW)
        {
            stareTimer++;
        } else
        {
            inbetweenStaringTimer++;
        }

    }
    public void BeginTalking(Collider other)
    {
        BackgroundNpc OtherBNPC = other.GetComponent<BackgroundNpc>();

        if(OtherBNPC.brainState != BrainStates.DRUMMING && OtherBNPC.brainState != BrainStates.SINGING)
        {
            if (inbetweenTalkingTimer / 60 > TalkBreakTime && OtherBNPC.inbetweenTalkingTimer / 60 > OtherBNPC.TalkBreakTime)
            {
                //only begin talking if the other person is not talking yet or you're the one
                //they're talkikng to
                if (OtherBNPC.brainState != BrainStates.TALKING
                    || OtherBNPC.npcTalkingTo == gameObject)
                {
                    if (brainState != BrainStates.TALKING)
                    {
                        npcTalkingTo = other.transform;
                        if (npcTalkingTo != null)
                        {
                            //make sure they talk back
                            if (OtherBNPC.npcTalkingTo == null)
                            {
                                OtherBNPC.BeginTalking(GetComponent<Collider>());
                            }

                            StateBeforeTalking = brainState;
                            brainState = BrainStates.TALKING;
                            //reset the amount of break from talking there is
                            inbetweenTalkingTimer = 0;
                        }
                    }
                }

            }
        }
        
    }
    private void chooseNewWanderTarget()
    {
        //using the scale here for radius, that way objects can be set up to be visually nice
        RandomWanderPos = RandomNavSphere(wanderRegion.position, wanderRegion.lossyScale.x, -1);
        currentWanderSwitch = Random.Range(ChangeDestMin * 60, ChangeDestMax * 60);
        destinationTimer = 0;
    }
    // Update is called once per frame
    void Update()
    {
        
        ConstantBehavior();
        if (previousBrainState != brainState)
        {
            changeState();
            previousBrainState = brainState;
        }
    }

    private void changeState()
    {
        
        switch (brainState)
        {
            case BrainStates.STAREATPOWWOW:
                if (agent.isActiveAndEnabled)
                {
                    agent.ResetPath();
                }
                animator.SetTrigger("StartLookingAround");
                break;
            case BrainStates.STANDING:
                animator.SetTrigger("StartIdle");
                agent.updateRotation = true;
                break;
            case BrainStates.WANDERING:
                agent.enabled = true;
                agent.updateRotation = true;
                break;
            case BrainStates.TALKING:
                

                if (agent.isActiveAndEnabled)
                {
                    //stop going to current destination immediately
                    agent.isStopped = true;
                    agent.ResetPath();
                    Vector3 direction =  npcTalkingTo.position - transform.position;
                    //this calculations is as follows
                    // your position + the difference in yalls position is the halfwaypoint between
                    //THIS DETERMINES HOW FAR APART THEY ARE WHEN THEY ARE TALKING
                    beginWalkingTo(transform.position + direction/ConstantTalkingDistance);
                    agent.updateRotation = false;

                    agent.isStopped = false;
                }
                transform.LookAt(npcTalkingTo.position);
                animator.speed = Random.Range(0.75f, 1.25f);
                animator.SetTrigger("StartHandTalkA");

                break;

            case BrainStates.SITTING:
                animator.SetTrigger("StartSitting");
                break;
            case BrainStates.DRUMMING:
                animator.SetTrigger("StartDrumming");
                break;
            case BrainStates.SINGING:
                animator.SetTrigger("StartScrubSong");
                break;

        }
    }
    private void ConstantBehavior()
    {
        IsRunningAnimation = animator.GetCurrentAnimatorStateInfo(0).IsName("Run");
        switch (brainState)
        {
            case BrainStates.STAREATPOWWOW:
                AnimatorStateInfo currentState = animator.GetCurrentAnimatorStateInfo(0);
                if (currentState.normalizedTime >= 1.0f)
                {
                    animator.SetTrigger("StartLookingAround");
                }
                agent.updateRotation = false;
                transform.LookAt(LocationToStare);
                if (stareTimer / 60 >= timeToStare)
                {
                    stareTimer = 0;
                    brainState = BrainStates.WANDERING;
                    if (agent.isActiveAndEnabled)
                        beginWalkingTo(RandomWanderPos);
                }
                break;
            case BrainStates.STANDING:
                agent.enabled = false;
                break;
            case BrainStates.WANDERING:
                animator.speed = agent.speed * animationSpeedMultiplier;
                //update everytime it changes, but not constantly
                if (prevRandomWanderPos != RandomWanderPos)
                {
                    beginWalkingTo(RandomWanderPos);
                    prevRandomWanderPos = RandomWanderPos;
                }
                
                //staring edgecase
                if (LocationToStare != null && !IsOnStairs && inbetweenStaringTimer / 60 > inbetweenStaringTime)
                {
                    int rand = Random.Range(0, 1);
                    float dist = Vector3.Distance(transform.position, LocationToStare.position);
                    if (rand == 0 && dist < maxStareDistance)
                    {
                        brainState = BrainStates.STAREATPOWWOW;
                    }
                    inbetweenStaringTimer = 0;
                }
                WalkWhenMoving();
                break;
            case BrainStates.TALKING:
                
                transform.LookAt(npcTalkingTo.position);
                //END TALKING STATE
                if (npcTalkingToTimer / 60 > npcTalkTime)
                {
                    brainState = StateBeforeTalking;
                    if (StateBeforeTalking == BrainStates.TALKING)
                    {
                        brainState = BrainStates.WANDERING;
                    }
                    npcTalkingTo = null;
                    if (agent.isActiveAndEnabled)
                        beginWalkingTo(RandomWanderPos);

                    npcTalkingToTimer = 0;
                }
                

                //if the person you're talking to is really far away then give up
                if (npcTalkingTo != null && Vector3.Distance(npcTalkingTo.position, transform.position) > maxTalkingDistance)
                {
                    ForceEndTalking();
                }
                break;
        }
    }
    private void ForceEndTalking()
    {
        npcTalkingToTimer = npcTalkTime * 100;
    }
    private void WalkWhenMoving() 
    {
        AnimatorStateInfo currentState = animator.GetCurrentAnimatorStateInfo(0);
        if (agent != null && agent.isOnNavMesh && agent.remainingDistance <= agent.stoppingDistance)
        {
            //only stop walking, that way another animation can be played
            if (!currentState.IsName("Idle"))
                animator.SetTrigger("StartIdle");
        }
        else
        {
            if (!currentState.IsName("Walk") && !currentState.IsName("Run"))
                animator.SetTrigger("StartWalk");
        }
    }

    public static Vector3 RandomNavSphere(Vector3 origin, float dist, int layermask)
    {
        Vector3 randDirection = Random.insideUnitSphere * dist;

        randDirection += origin;

        NavMeshHit navHit;

        NavMesh.SamplePosition(randDirection, out navHit, dist, layermask);

        return navHit.position;
    }
    //after blipping from disableComponentOnNpcMoving it needs to start walking again
    private void OnEnable()
    {
        if (isReabling)
        {
            if (brainState == BrainStates.WANDERING && RandomWanderPos != null)
            {
                beginWalkingTo(RandomWanderPos);
            }
        }
        
    }
    private void OnDisable()
    {
        isReabling = true;
    }

    //this is here because in the past I needed to do multiple things
    //to begin walking, now its only this one function, left it
    //incase I needed to add more
    private void beginWalkingTo(Vector3 pos)
    {
        if (pos == Vector3.negativeInfinity || pos == Vector3.positiveInfinity)
        {
            return;
        }
        if (agent != null && agent.isOnNavMesh)
            agent.SetDestination(pos);
    }
    
}
